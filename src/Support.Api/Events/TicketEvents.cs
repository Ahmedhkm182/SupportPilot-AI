using System.Text.Json;
using Confluent.Kafka;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.Domain;

namespace Support.Api.Events;

public record TicketEvent(Guid EventId, string Type, int TicketId, string Status, DateTimeOffset OccurredAt);

public sealed class TicketHub : Hub { }

public sealed class TicketChanges(SupportDbContext db, IHubContext<TicketHub> hub, ILogger<TicketChanges> logger)
{
    public async Task SaveAsync(Ticket ticket, string type, CancellationToken ct, string? detail = null)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        ticket.RecordChange(type, detail ?? type switch
        {
            "TicketCreated" => "Ticket created",
            "TicketStatusChanged" or "TicketReopened" => $"Status: {ticket.Status}",
            "TicketAssigned" => $"Assignment: {ticket.AssignedTo ?? "Unassigned"}",
            "TicketPriorityChanged" => $"Priority: {ticket.Priority}",
            "TicketCustomerUpdated" => "Customer linked",
            _ => type
        });
        await db.SaveChangesAsync(ct);
        var evt = new TicketEvent(Guid.NewGuid(), type, ticket.Id, ticket.Status.ToString(), DateTimeOffset.UtcNow);
        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = evt.EventId,
            EventType = type,
            Payload = JsonSerializer.Serialize(evt)
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        try { await hub.Clients.All.SendAsync("TicketUpdated", evt, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Live update failed for event {EventId}", evt.EventId);
        }
    }
}

public sealed class OutboxPublisher(IServiceScopeFactory scopes, IConfiguration config, ILogger<OutboxPublisher> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var brokers = config["Kafka:BootstrapServers"];
        if (string.IsNullOrWhiteSpace(brokers)) return;
        using var producer = new ProducerBuilder<string, string>(new ProducerConfig { BootstrapServers = brokers }).Build();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<SupportDbContext>();
                var pending = await db.OutboxMessages.Where(x => x.PublishedAt == null)
                    .OrderBy(x => x.CreatedAt).Take(50).ToListAsync(stoppingToken);
                foreach (var item in pending)
                {
                    var evt = JsonSerializer.Deserialize<TicketEvent>(item.Payload)!;
                    await producer.ProduceAsync(config["Kafka:Topic"] ?? "support.ticket-events",
                        new Message<string, string> { Key = evt.TicketId.ToString(), Value = item.Payload }, stoppingToken);
                    item.PublishedAt = DateTimeOffset.UtcNow;
                    await db.SaveChangesAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning(ex, "Outbox delivery failed; retrying"); }
            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        }
    }
}
