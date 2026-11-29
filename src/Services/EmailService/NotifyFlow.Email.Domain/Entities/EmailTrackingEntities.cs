namespace NotifyFlow.Email.Domain.Entities;

public sealed class EmailProviderEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ProviderEventId { get; set; } = string.Empty;
    public string ProviderName { get; set; } = "Brevo";
    public string EventType { get; set; } = string.Empty;
    public string? ProviderMessageId { get; set; }
    public string? EmailRequestId { get; set; }
    public string? RecipientEmail { get; set; }
    public DateTime EventTimestampUtc { get; set; }
    public string RawPayloadJson { get; set; } = "{}";
    public bool IsProcessed { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
    public string? ProcessingError { get; set; }
    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class EmailAuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmailRequestId { get; set; }
    public EmailRequest EmailRequest { get; set; } = null!;
    public string Action { get; set; } = string.Empty;
    public string? PreviousStatus { get; set; }
    public string? NewStatus { get; set; }
    public string Actor { get; set; } = "System";
    public string? Notes { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ProcessedMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string MessageId { get; set; } = string.Empty;
    public string ConsumerName { get; set; } = string.Empty;
    public DateTime ProcessedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class DailyEmailQuota
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly QuotaDateUtc { get; set; }
    public int DailyLimit { get; set; } = 300;
    public int SafetyThreshold { get; set; } = 270;
    public int UsedCount { get; set; }
    public int ReservedCount { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class EmailQuotaReservation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ReservationId { get; set; } = string.Empty;
    public DateOnly QuotaDateUtc { get; set; }
    public Guid EmailRequestId { get; set; }
    public EmailRequest EmailRequest { get; set; } = null!;
    public string Status { get; set; } = "Reserved";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAtUtc { get; set; }
}
