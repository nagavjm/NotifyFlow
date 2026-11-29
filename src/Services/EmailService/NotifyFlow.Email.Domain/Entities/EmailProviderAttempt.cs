using NotifyFlow.Email.Domain.Enums;

namespace NotifyFlow.Email.Domain.Entities;

public sealed class EmailProviderAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string AttemptId { get; set; } = string.Empty;
    public Guid EmailRequestId { get; set; }
    public EmailRequest EmailRequest { get; set; } = null!;
    public string ProviderName { get; set; } = string.Empty;
    public AttemptStatus Status { get; set; } = AttemptStatus.Sending;
    public int? HttpStatusCode { get; set; }
    public string? ProviderMessageId { get; set; }
    public string? RequestMetadataJson { get; set; }
    public string? ResponseMetadataJson { get; set; }
    public string? ErrorMessage { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
}
