using Microsoft.AspNetCore.Mvc;

namespace AI.Service.Controllers;

[ApiController]
public sealed class HealthController(KnowledgeReadiness readiness) : ControllerBase
{
    [HttpGet("/health")]
    public IActionResult Get() => readiness.IsReady
        ? Ok(new { status = "healthy" })
        : StatusCode(StatusCodes.Status503ServiceUnavailable, new { status = "initializing" });
}
