using System.Text.Json;
using Confluent.Kafka;

namespace AI.Service;

public record TicketEvent(Guid EventId, string Type, int TicketId, string Status, DateTimeOffset OccurredAt);

public sealed class TicketConsumer(IConfiguration config, Assistant assistant, KnowledgeStore store, KnowledgeReadiness readiness,
    ILogger<TicketConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var brokers = config["Kafka:BootstrapServers"];
        if (string.IsNullOrWhiteSpace(brokers)) return;
        if (string.IsNullOrWhiteSpace(config["AI:ApiKey"]))
        {
            logger.LogInformation("Ticket summaries are paused until a model provider key is configured.");
            return;
        }
        while (!readiness.IsReady)
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = brokers,
            GroupId = "supportpilot-ai-summaries",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        }).Build();
        consumer.Subscribe(config["Kafka:Topic"] ?? "support.ticket-events");
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<string, string> message;
                try { message = consumer.Consume(stoppingToken); }
                catch (ConsumeException ex)
                {
                    logger.LogWarning(ex, "Kafka consume failed");
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                    continue;
                }
                TicketEvent? evt;
                try { evt = JsonSerializer.Deserialize<TicketEvent>(message.Message.Value); }
                catch (JsonException ex)
                {
                    logger.LogWarning(ex, "Skipping malformed ticket event");
                    consumer.Commit(message);
                    continue;
                }
                if (evt is not null && evt.Type is "TicketCreated" or "TicketMessageAdded" or "TicketStatusChanged")
                {
                    while (!stoppingToken.IsCancellationRequested)
                    {
                        try
                        {
                            var summary = await assistant.SummarizeAsync(evt.TicketId, stoppingToken);
                            await store.SaveSummaryAsync(evt.TicketId, summary, stoppingToken);
                            break;
                        }
                        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                        {
                            logger.LogWarning(ex, "Summary failed for ticket {TicketId}; retrying", evt.TicketId);
                            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
                        }
                    }
                }
                consumer.Commit(message);
            }
        }
        finally { consumer.Close(); }
    }
}
