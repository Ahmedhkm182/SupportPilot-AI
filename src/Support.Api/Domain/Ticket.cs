namespace Support.Api.Domain;

public enum TicketStatus { Open, InProgress, Resolved }

public sealed class Ticket
{
    private Ticket() { }

    public Ticket(string subject, string description)
    {
        Subject = RequireText(subject, nameof(subject), 200);
        Description = RequireText(description, nameof(description), 4000);
        CreatedAt = DateTimeOffset.UtcNow;
        Status = TicketStatus.Open;
    }

    public int Id { get; private set; }
    public string Subject { get; private set; } = "";
    public string Description { get; private set; } = "";
    public TicketStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public List<TicketMessage> Messages { get; private set; } = [];

    public void ChangeStatus(TicketStatus status)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentException("Unknown ticket status.");
        Status = status;
    }

    public TicketMessage AddMessage(string author, string body)
    {
        var message = new TicketMessage(
            RequireText(author, nameof(author), 100),
            RequireText(body, nameof(body), 4000));
        Messages.Add(message);
        return message;
    }

    private static string RequireText(string? value, string name, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > maxLength)
            throw new ArgumentException($"{name} is required and must be at most {maxLength} characters.");
        return trimmed;
    }
}

public sealed class TicketMessage
{
    private TicketMessage() { }
    internal TicketMessage(string author, string body)
    {
        Author = author;
        Body = body;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public int Id { get; private set; }
    public int TicketId { get; private set; }
    public string Author { get; private set; } = "";
    public string Body { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
}
