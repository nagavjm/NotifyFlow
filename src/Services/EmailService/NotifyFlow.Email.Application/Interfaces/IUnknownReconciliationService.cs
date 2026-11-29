namespace NotifyFlow.Email.Application.Interfaces;

public sealed record UnknownEmailDto(
    Guid Id,
    string EmailRequestId,
    string SourceService,
    string TemplateCode,
    string RecipientEmail,
    string Status,
    string? ProviderMessageId,
    string? LastError,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record ManualResendRequest(
    bool AcknowledgeDuplicateRisk,
    string? Reason);

public sealed record ManualResendResult(
    bool Succeeded,
    string NewStatus,
    string? ProviderMessageId,
    string? Message);

public interface IUnknownReconciliationService
{
    Task<int> RecoverStuckSendingAttemptsAsync(TimeSpan stuckThreshold, CancellationToken cancellationToken = default);
    Task<int> EscalateUnresolvedUnknownsAsync(TimeSpan unknownGracePeriod, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UnknownEmailDto>> GetUnknownAndManualReviewAsync(CancellationToken cancellationToken = default);
    Task<ManualResendResult> ControlledResendAsync(Guid emailRequestId, ManualResendRequest request, string actor, CancellationToken cancellationToken = default);
}
