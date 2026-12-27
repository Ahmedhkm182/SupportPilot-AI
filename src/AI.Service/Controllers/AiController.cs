using Microsoft.AspNetCore.Mvc;

namespace AI.Service.Controllers;

[ApiController]
[Route("api/ai")]
public sealed class AiController(Assistant assistant, KnowledgeStore store) : ControllerBase
{
    [HttpPost("ask")]
    public async Task<IActionResult> Ask(AskRequest input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Question)) return BadRequest();
        return Ok(await assistant.AskAsync(input.Question, ct));
    }

    [HttpPost("agent")]
    public async Task<IActionResult> Agent(AskRequest input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Question)) return BadRequest();
        return Ok(new { answer = await assistant.RunAgentAsync(input.Question, ct) });
    }

    [HttpGet("summaries/{ticketId:int}")]
    public async Task<IActionResult> Summary(int ticketId, CancellationToken ct)
    {
        var summary = await store.GetSummaryAsync(ticketId, ct);
        return summary is null ? NotFound() : Ok(new { ticketId, summary });
    }
}

public record AskRequest(string Question);
