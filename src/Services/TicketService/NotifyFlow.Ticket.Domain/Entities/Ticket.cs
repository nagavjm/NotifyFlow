namespace NotifyFlow.Ticket.Domain.Entities;

public sealed class Ticket
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Priority { get; private set; } = "Medium";
    public string Status { get; private set; } = "Open";
    public string RequesterEmail { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private Ticket() { }

    public static Ticket Create(string title, string description, string priority, string requesterEmail)
    {
        return new Ticket
        {
            Id = Guid.NewGuid(),
            Title = title.Trim(),
            Description = description.Trim(),
            Priority = priority.Trim(),
            Status = "Open",
            RequesterEmail = requesterEmail.Trim().ToLowerInvariant(),
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    public void Update(string title, string description, string priority, string status)
    {
        Title = title.Trim();
        Description = description.Trim();
        Priority = priority.Trim();
        Status = status.Trim();
        UpdatedAtUtc = DateTime.UtcNow;
    }
}
