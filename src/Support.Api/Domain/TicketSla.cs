namespace Support.Api.Domain;

public enum TicketPriority { Low, Normal, High, Urgent }
public enum MessageSender { Unknown, Customer, Agent }

public static class SlaPolicy
{
    public static (TimeSpan Response, TimeSpan Resolution) Targets(TicketPriority priority) => priority switch
    {
        TicketPriority.Low => (TimeSpan.FromHours(8), TimeSpan.FromHours(72)),
        TicketPriority.Normal => (TimeSpan.FromHours(4), TimeSpan.FromHours(24)),
        TicketPriority.High => (TimeSpan.FromHours(1), TimeSpan.FromHours(8)),
        TicketPriority.Urgent => (TimeSpan.FromMinutes(15), TimeSpan.FromHours(4)),
        _ => throw new ArgumentOutOfRangeException(nameof(priority))
    };
}

public sealed class TicketHistory
{
    private TicketHistory() { }
    internal TicketHistory(string type, string detail)
    {
        Type = type;
        Detail = detail;
        CreatedAt = DateTimeOffset.UtcNow;
    }
    public int Id { get; private set; }
    public int TicketId { get; private set; }
    public string Type { get; private set; } = "";
    public string Detail { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
}
