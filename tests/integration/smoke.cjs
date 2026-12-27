const assert = require('node:assert/strict');
const support = process.env.SUPPORT_URL || 'http://localhost:5080';
const ai = process.env.AI_URL || 'http://localhost:5081';

async function post(url, body) {
  const response = await fetch(url, { method: 'POST',
    headers: { 'content-type': 'application/json' }, body: JSON.stringify(body) });
  if (!response.ok) throw new Error(`${url} returned ${response.status}`);
  return response.status === 204 ? null : response.json();
}

async function main() {
  let readyServices = false;
  for (let attempt = 0; attempt < 90; attempt++) {
    try {
      const checks = await Promise.all([fetch(support + '/health'), fetch(ai + '/health')]);
      if (checks.every(response => response.ok)) { readyServices = true; break; }
    } catch {}
    await new Promise(resolve => setTimeout(resolve, 2000));
  }
  assert.ok(readyServices, 'Services did not become ready');
  const hub = new URL('/hubs/tickets', support);
  hub.protocol = hub.protocol === 'https:' ? 'wss:' : 'ws:';
  const socket = new WebSocket(hub);
  let ticketId;
  let resolveReady, resolveEvent, rejectEvent;
  const ready = new Promise(resolve => { resolveReady = resolve; });
  const event = new Promise((resolve, reject) => { resolveEvent = resolve; rejectEvent = reject; });
  const timeout = setTimeout(() => rejectEvent(new Error('SignalR timeout')), 30000);
  socket.onopen = () => socket.send(JSON.stringify({ protocol: 'json', version: 1 }) + '\x1e');
  socket.onerror = () => rejectEvent(new Error('SignalR connection failed'));
  socket.onmessage = e => {
    for (const frame of String(e.data).split('\x1e').filter(Boolean)) {
      const message = JSON.parse(frame);
      if (!message.type) resolveReady();
      if (message.type === 1 && message.target === 'TicketUpdated' &&
          message.arguments[0].ticketId === ticketId) resolveEvent(message.arguments[0]);
    }
  };
  await Promise.race([ready, event]);
  const ticket = await post(support + '/api/tickets', {
    subject: 'Refund request', description: 'Please return my unopened item.' });
  ticketId = ticket.id;
  // The event can arrive before the HTTP response. A second update gives a deterministic check.
  const update = await post(support + `/api/tickets/${ticketId}/messages`, {
    author: 'Customer', body: 'The item is unopened.' });
  assert.ok(update.id);
  await event;
  clearTimeout(timeout);
  socket.close();
  const doc = await post(ai + '/api/knowledge/documents', {
    title: 'Refund policy', text: 'Unopened items can be returned within 14 days.' });
  assert.equal(doc.state, 'Draft');
  await post(ai + `/api/knowledge/versions/${doc.id}/submit`, {});
  await post(ai + `/api/knowledge/versions/${doc.id}/publish`, {});
  const answer = await post(ai + '/api/ai/ask', { question: 'When can I return an unopened item?' });
  assert.ok(answer.sources.length > 0);
  const suggestion = await post(ai + `/api/ai/tickets/${ticketId}/suggestion`, {});
  assert.ok(suggestion.draft && suggestion.sources.length);
  const agent = await post(ai + '/api/ai/agent', {
    question: `Summarize ticket ${ticketId} and find the refund policy.` });
  assert.ok(agent.answer);
  let summary;
  for (let attempt = 0; attempt < 60; attempt++) {
    const response = await fetch(ai + `/api/ai/summaries/${ticketId}`);
    if (response.ok) { summary = await response.json(); break; }
    await new Promise(resolve => setTimeout(resolve, 2000));
  }
  assert.ok(summary?.summary);
  console.log('PASS: tickets, SignalR, policy publishing, RAG sources, suggestions, agent tools, Kafka summary');
}
main().catch(error => { console.error(error); process.exit(1); });
