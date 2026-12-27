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
        var ticket = new Ticket(request.Subject, request.Description, request.CustomerReference, request.CustomerName);
        db.Tickets.Add(ticket);
        await changes.SaveAsync(ticket, "TicketCreated", ct);
        return Created($"/api/tickets/{ticket.Id}", ticket);
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? customerReference, CancellationToken ct)
    {
        var query = db.Tickets.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(customerReference))
            query = query.Where(t => t.CustomerReference == customerReference.Trim());
        return Ok(await query.OrderByDescending(t => t.CreatedAt).ToListAsync(ct));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var ticket = await db.Tickets.AsNoTracking().Include(t => t.Messages)
            .Include(t => t.History.OrderByDescending(h => h.CreatedAt)).AsSplitQuery()
            .SingleOrDefaultAsync(t => t.Id == id, ct);
        return ticket is null ? NotFound() : Ok(ticket);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(int id, UpdateStatus request, CancellationToken ct)
    {
        var ticket = await db.Tickets.FindAsync([id], ct);
        if (ticket is null) return NotFound();
        if (ticket.Status == request.Status) return Ok(ticket);
        ticket.ChangeStatus(request.Status);
        await changes.SaveAsync(ticket, "TicketStatusChanged", ct);
        return Ok(ticket);
    }

    [HttpPatch("{id:int}/priority")]
    public async Task<IActionResult> SetPriority(int id, UpdatePriority request, CancellationToken ct)
    {
        var ticket = await db.Tickets.FindAsync([id], ct);
        if (ticket is null) return NotFound();
        if (ticket.Priority == request.Priority) return Ok(ticket);
        ticket.SetPriority(request.Priority);
        await changes.SaveAsync(ticket, "TicketPriorityChanged", ct);
        return Ok(ticket);
    }

    [HttpPatch("{id:int}/assignment")]
    public async Task<IActionResult> Assign(int id, UpdateAssignment request, CancellationToken ct)
    {
        var ticket = await db.Tickets.FindAsync([id], ct);
        if (ticket is null) return NotFound();
        ticket.Assign(request.Agent);
        await changes.SaveAsync(ticket, "TicketAssigned", ct);
        return Ok(ticket);
    }

    [HttpPatch("{id:int}/customer")]
    public async Task<IActionResult> SetCustomer(int id, UpdateCustomer request, CancellationToken ct)
    {
        var ticket = await db.Tickets.FindAsync([id], ct);
        if (ticket is null) return NotFound();
        ticket.SetCustomer(request.Reference, request.Name);
        await changes.SaveAsync(ticket, "TicketCustomerUpdated", ct);
        return Ok(ticket);
    }

    [HttpPost("{id:int}/reopen")]
    public async Task<IActionResult> Reopen(int id, CancellationToken ct)
    {
        var ticket = await db.Tickets.FindAsync([id], ct);
        if (ticket is null) return NotFound();
        if (ticket.Status != TicketStatus.Resolved)
            return BadRequest(new { error = "Only resolved tickets can be reopened." });
        ticket.ChangeStatus(TicketStatus.Open);
        await changes.SaveAsync(ticket, "TicketReopened", ct);
        return Ok(ticket);
    }

    [HttpPost("{id:int}/messages")]
    public async Task<IActionResult> AddMessage(int id, AddMessage request, CancellationToken ct)
    {
        var ticket = await db.Tickets.Include(t => t.Messages).SingleOrDefaultAsync(t => t.Id == id, ct);
        if (ticket is null) return NotFound();
        var message = ticket.AddMessage(request.Author, request.Body, request.Sender);
        await changes.SaveAsync(ticket, "TicketMessageAdded", ct, $"Message from {message.Sender}");
        return Ok(message);
    }
}

public record CreateTicket(string Subject, string Description, string? CustomerReference = null, string? CustomerName = null);
public record UpdateStatus(TicketStatus Status);
public record UpdatePriority(TicketPriority Priority);
public record UpdateAssignment(string? Agent);
public record UpdateCustomer(string Reference, string Name);
public record AddMessage(string Author, string Body, MessageSender Sender = MessageSender.Agent);
