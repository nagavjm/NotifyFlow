namespace NotifyFlow.Messaging.Contracts.Events;

public sealed record EmailRequestedEvent
{
    public string EventId { get; init; } = Guid.NewGuid().ToString("N");
    public string EmailRequestId { get; init; } = Guid.NewGuid().ToString("N");
    public string SourceService { get; init; } = string.Empty;
    public string TemplateCode { get; init; } = string.Empty;
    public string RecipientEmail { get; init; } = string.Empty;
    public Dictionary<string, object?> DynamicData { get; init; } = new();
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
    public string CorrelationId { get; init; } = string.Empty;
}
