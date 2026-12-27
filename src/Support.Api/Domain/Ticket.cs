namespace Support.Api.Domain;

public enum TicketStatus { Open, InProgress, Resolved }

public sealed class Ticket
{
    private Ticket() { }

    public Ticket(string subject, string description, string? customerReference = null, string? customerName = null)
    {
        Subject = RequireText(subject, nameof(subject), 200);
        Description = RequireText(description, nameof(description), 4000);
        CustomerReference = OptionalText(customerReference, nameof(customerReference), 100);
        CustomerName = OptionalText(customerName, nameof(customerName), 100);
        CreatedAt = DateTimeOffset.UtcNow;
        Status = TicketStatus.Open;
        SlaTracked = true;
    }

    public int Id { get; private set; }
    public string Subject { get; private set; } = "";
    public string Description { get; private set; } = "";
    public TicketStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public string? CustomerReference { get; private set; }
    public string? CustomerName { get; private set; }
    public string? AssignedTo { get; private set; }
    public TicketPriority Priority { get; private set; } = TicketPriority.Normal;
    public bool SlaTracked { get; private set; }
    public DateTimeOffset? FirstResponseAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public DateTimeOffset? ResponseDueAt => SlaTracked ? CreatedAt + SlaPolicy.Targets(Priority).Response : null;
    public DateTimeOffset? ResolutionDueAt => SlaTracked ? CreatedAt + SlaPolicy.Targets(Priority).Resolution : null;
    public List<TicketMessage> Messages { get; private set; } = [];
    public List<TicketHistory> History { get; private set; } = [];

    public void ChangeStatus(TicketStatus status)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentException("Unknown ticket status.");
        if (status == Status) return;
        var allowed = (Status, status) switch
        {
            (TicketStatus.Open, TicketStatus.InProgress) => true,
            (TicketStatus.InProgress, TicketStatus.Resolved) => true,
            (TicketStatus.Resolved, TicketStatus.Open) => true,
            _ => false
        };
        if (!allowed) throw new ArgumentException($"Cannot move a ticket from {Status} to {status}.");
        Status = status;
        if (status == TicketStatus.Resolved) ResolvedAt = DateTimeOffset.UtcNow;
        if (status == TicketStatus.Open) ResolvedAt = null;
    }

    public void SetPriority(TicketPriority priority)
    {
        if (!Enum.IsDefined(priority)) throw new ArgumentException("Unknown ticket priority.");
        Priority = priority;
    }

    public void RecordChange(string type, string detail) => History.Add(new(type, detail));

    public void Assign(string? agent)
    {
        AssignedTo = OptionalText(agent, nameof(agent), 100);
    }

    public void SetCustomer(string reference, string name)
    {
        CustomerReference = RequireText(reference, nameof(reference), 100);
        CustomerName = RequireText(name, nameof(name), 100);
    }

    public TicketMessage AddMessage(string author, string body, MessageSender sender = MessageSender.Agent)
    {
        if (sender is not (MessageSender.Agent or MessageSender.Customer))
            throw new ArgumentException("Unknown message sender.");
        var message = new TicketMessage(
            RequireText(author, nameof(author), 100),
            RequireText(body, nameof(body), 4000), sender);
        Messages.Add(message);
        if (sender == MessageSender.Agent && FirstResponseAt is null) FirstResponseAt = message.CreatedAt;
        return message;
    }

    private static string RequireText(string? value, string name, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > maxLength)
            throw new ArgumentException($"{name} is required and must be at most {maxLength} characters.");
        return trimmed;
    }

    private static string? OptionalText(string? value, string name, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return RequireText(value, name, maxLength);
    }
}

public sealed class TicketMessage
{
    private TicketMessage() { }
    internal TicketMessage(string author, string body, MessageSender sender)
    {
        Author = author;
        Body = body;
        Sender = sender;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public int Id { get; private set; }
    public int TicketId { get; private set; }
    public string Author { get; private set; } = "";
    public string Body { get; private set; } = "";
    public MessageSender Sender { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
