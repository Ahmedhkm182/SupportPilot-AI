using Microsoft.AspNetCore.Mvc;

namespace AI.Service.Controllers;

[ApiController]
[Route("api/knowledge")]
public sealed class KnowledgeController(KnowledgeStore store) : ControllerBase
{
    [HttpGet("documents")]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await store.ListPoliciesAsync(ct));

    [HttpPost("documents")]
    public Task<IActionResult> Create(PolicyInput input, CancellationToken ct) =>
        CreateDraft(input, null, ct);

    [HttpPost("documents/{documentId:guid}/versions")]
    public Task<IActionResult> NewVersion(Guid documentId, PolicyInput input, CancellationToken ct) =>
        CreateDraft(input, documentId, ct);

    private async Task<IActionResult> CreateDraft(PolicyInput input, Guid? documentId, CancellationToken ct)
    {
        if (!Valid(input)) return BadRequest(new { error = "Provide a title and text within the documented limits." });
        try { return Ok(await store.CreateDraftAsync(input.Title.Trim(), input.Text.Trim(), documentId, ct)); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    [HttpPut("versions/{id:guid}")]
    public async Task<IActionResult> Edit(Guid id, PolicyInput input, CancellationToken ct)
    {
        if (!Valid(input)) return BadRequest(new { error = "Provide a title and text within the documented limits." });
        return await store.EditDraftAsync(id, input.Title.Trim(), input.Text.Trim(), ct)
            ? NoContent() : Conflict(new { error = "Only drafts can be edited." });
    }

    [HttpPost("versions/{id:guid}/submit")]
    public Task<IActionResult> Submit(Guid id, CancellationToken ct) => Move(id, PolicyWorkflow.InReview, ct);

    [HttpPost("versions/{id:guid}/return")]
    public Task<IActionResult> Return(Guid id, CancellationToken ct) => Move(id, PolicyWorkflow.Draft, ct);

    [HttpPost("versions/{id:guid}/publish")]
    public Task<IActionResult> Publish(Guid id, CancellationToken ct) => Move(id, PolicyWorkflow.Published, ct);

    private async Task<IActionResult> Move(Guid id, string state, CancellationToken ct)
    {
        try
        {
            return await store.MovePolicyAsync(id, state, ct)
                ? NoContent() : Conflict(new { error = "This version cannot move to that stage. Refresh and try again." });
        }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    private static bool Valid(PolicyInput input) =>
        !string.IsNullOrWhiteSpace(input.Title) && input.Title.Length <= 200 &&
        !string.IsNullOrWhiteSpace(input.Text) && input.Text.Length <= 100_000;
}

public record PolicyInput(string Title, string Text);
