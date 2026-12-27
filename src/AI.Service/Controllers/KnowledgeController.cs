using Microsoft.AspNetCore.Mvc;

namespace AI.Service.Controllers;

[ApiController]
[Route("api/knowledge")]
public sealed class KnowledgeController(KnowledgeStore store) : ControllerBase
{
    [HttpPost("documents")]
    public async Task<IActionResult> Ingest(DocumentInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > 200 ||
            string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > 100_000)
            return BadRequest(new { error = "Provide a title and text within the documented limits." });
        var result = await store.IngestAsync(input.Title.Trim(), input.Text, ct);
        return Created($"/api/knowledge/documents/{result.Id}", result);
    }
}

public record DocumentInput(string Title, string Text);
