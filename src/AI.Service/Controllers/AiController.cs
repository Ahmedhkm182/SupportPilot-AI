using System.Text.Json;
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

    [HttpPost("tickets/{ticketId:int}/suggestion")]
    public async Task<IActionResult> Suggest(int ticketId, CancellationToken ct)
    {
        if (ticketId <= 0) return BadRequest();
        try { return Ok(await assistant.SuggestAsync(ticketId, ct)); }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) { return NotFound(); }
        catch (JsonException) { return StatusCode(502, new { error = "The model returned an invalid suggestion. Try again." }); }
    }
}

public record AskRequest(string Question);
