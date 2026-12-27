using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.Domain;
using Support.Api.Events;

namespace Support.Api.Controllers;

[ApiController]
[Route("api/tickets")]
public sealed class TicketsController(SupportDbContext db, TicketChanges changes) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateTicket request, CancellationToken ct)
    {
        var ticket = new Ticket(request.Subject, request.Description);
        db.Tickets.Add(ticket);
        await changes.SaveAsync(ticket, "TicketCreated", ct);
        return Created($"/api/tickets/{ticket.Id}", ticket);
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await db.Tickets.AsNoTracking().OrderByDescending(t => t.CreatedAt).ToListAsync(ct));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var ticket = await db.Tickets.AsNoTracking().Include(t => t.Messages)
            .SingleOrDefaultAsync(t => t.Id == id, ct);
        return ticket is null ? NotFound() : Ok(ticket);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(int id, UpdateStatus request, CancellationToken ct)
    {
        var ticket = await db.Tickets.FindAsync([id], ct);
        if (ticket is null) return NotFound();
        ticket.ChangeStatus(request.Status);
        await changes.SaveAsync(ticket, "TicketStatusChanged", ct);
        return Ok(ticket);
    }

    [HttpPost("{id:int}/messages")]
    public async Task<IActionResult> AddMessage(int id, AddMessage request, CancellationToken ct)
    {
        var ticket = await db.Tickets.Include(t => t.Messages).SingleOrDefaultAsync(t => t.Id == id, ct);
        if (ticket is null) return NotFound();
        var message = ticket.AddMessage(request.Author, request.Body);
        await changes.SaveAsync(ticket, "TicketMessageAdded", ct);
        return Ok(message);
    }
}

public record CreateTicket(string Subject, string Description);
public record UpdateStatus(TicketStatus Status);
public record AddMessage(string Author, string Body);
