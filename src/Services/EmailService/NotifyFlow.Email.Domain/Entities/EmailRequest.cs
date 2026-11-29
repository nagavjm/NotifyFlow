using NotifyFlow.Email.Domain.Enums;

namespace NotifyFlow.Email.Domain.Entities;

public sealed class EmailRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string EmailRequestId { get; set; } = string.Empty;
    public string EventId { get; set; } = string.Empty;
    public string SourceService { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;
    public string RecipientEmail { get; set; } = string.Empty;
    public string DynamicDataJson { get; set; } = "{}";
    public string? RenderedSubject { get; set; }
    public string? RenderedHtml { get; set; }
    public string? RenderedText { get; set; }
    public EmailStatus Status { get; set; } = EmailStatus.Pending;
    public string? ProviderMessageId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public int RetryCount { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public DateTime? LastEventOccurredAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public ICollection<EmailProviderAttempt> Attempts { get; set; } = new List<EmailProviderAttempt>();
    public ICollection<EmailAuditLog> AuditLogs { get; set; } = new List<EmailAuditLog>();
}
