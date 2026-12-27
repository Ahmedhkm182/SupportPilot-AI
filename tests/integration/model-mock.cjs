const http = require('node:http');

http.createServer(async (req, res) => {
  let body = '';
  for await (const part of req) body += part;
  let input;
  try { input = JSON.parse(body || '{}'); }
  catch { res.writeHead(400).end(); return; }
  let result;
  if (req.url === '/v1/embeddings') {
    const embedding = Array(1536).fill(0);
    embedding[0] = 1;
    result = { data: [{ embedding }] };
  } else if (req.url === '/v1/responses') {
    const items = Array.isArray(input.input) ? input.input : [];
    const outputs = items.filter(x => x.type === 'function_call_output');
    if (input.tools?.length && outputs.length < 2) {
      const name = outputs.length === 0 ? 'get_ticket' : 'search_knowledge';
      const ticketId = Number(String(items[0]?.content ?? '').match(/ticket\s+(\d+)/i)?.[1] ?? 1);
      const args = name === 'get_ticket' ? { ticketId } : { query: 'refund policy' };
      result = { output: [{ type: 'function_call', call_id: 'call_' + outputs.length,
        name, arguments: JSON.stringify(args) }] };
    } else {
      if (input.tools?.length && outputs.some(x => /unavailable|unknown tool/i.test(x.output))) {
        res.writeHead(400).end(); return;
      }
      if (input.tools?.length) {
        try {
          if (!JSON.parse(outputs[0].output).id || !JSON.parse(outputs[1].output).length) {
            res.writeHead(400).end(); return;
          }
        } catch { res.writeHead(400).end(); return; }
      }
      const text = input.instructions?.startsWith('Suggest a support response') ?
        JSON.stringify({ category: 'Billing', priority: 'Normal',
          draft: 'You can return unopened items within 14 days.', rationale: 'The refund policy applies.' }) :
        input.tools?.length ? 'Mock agent completed both tools.' :
        typeof input.input === 'string' && input.input.includes('passages') ?
          'Mock answer based on Refund policy, chunk 0.' : 'Mock ticket summary.';
      result = { output: [{ type: 'message', content: [{ type: 'output_text', text }] }] };
    }
  } else { res.writeHead(404).end(); return; }
  res.writeHead(200, { 'Content-Type': 'application/json' });
  res.end(JSON.stringify(result));
}).listen(Number(process.env.PORT || 3000), '0.0.0.0');
