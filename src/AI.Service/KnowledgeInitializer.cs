namespace AI.Service;

public sealed class KnowledgeReadiness
{
    public volatile bool IsReady;
}

public sealed class KnowledgeInitializer(
    KnowledgeStore store, KnowledgeReadiness readiness, ILogger<KnowledgeInitializer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                logger.LogInformation("Initializing the AI knowledge database.");
                await store.InitializeAsync(stoppingToken);
                readiness.IsReady = true;
                logger.LogInformation("AI knowledge database is ready.");
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "AI knowledge database initialization failed. Retrying in 15 seconds.");
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
            }
        }
    }
}
