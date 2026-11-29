namespace NotifyFlow.Email.Application.Interfaces;

public sealed record EmailSummaryDto(
    Guid Id,
    string EmailRequestId,
    string SourceService,
    string TemplateCode,
    string RecipientEmail,
    string Status,
    string? ProviderMessageId,
    int RetryCount,
    DateTime CreatedAtUtc,
    DateTime? SubmittedAtUtc,
    DateTime? DeliveredAtUtc);

public sealed record EmailAttemptDto(
    string AttemptId,
    string ProviderName,
    string Status,
    int? HttpStatusCode,
    string? ProviderMessageId,
    string? ErrorMessage,
    DateTime StartedAtUtc,
    DateTime? CompletedAtUtc);

public sealed record EmailEventDto(
    string ProviderEventId,
    string EventType,
    DateTime EventTimestampUtc,
    bool IsProcessed);

public sealed record EmailAuditLogDto(
    string Action,
    string? PreviousStatus,
    string? NewStatus,
    string Actor,
    string? Notes,
    DateTime CreatedAtUtc);

public sealed record EmailDetailDto(
    Guid Id,
    string EmailRequestId,
    string EventId,
    string SourceService,
    string TemplateCode,
    string RecipientEmail,
    string Status,
    string? ProviderMessageId,
    string? RenderedSubject,
    string? RenderedHtml,
    string? LastError,
    string CorrelationId,
    DateTime CreatedAtUtc,
    DateTime? SubmittedAtUtc,
    DateTime? DeliveredAtUtc,
    IReadOnlyList<EmailAttemptDto> Attempts,
    IReadOnlyList<EmailEventDto> Events,
    IReadOnlyList<EmailAuditLogDto> AuditLogs);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize);

public interface IEmailQueryService
{
    Task<PagedResult<EmailSummaryDto>> SearchAsync(
        string? search,
        string? status,
        string? sourceService,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<EmailDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
