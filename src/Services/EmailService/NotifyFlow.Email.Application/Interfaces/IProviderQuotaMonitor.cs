namespace NotifyFlow.Email.Application.Interfaces;

public sealed record QuotaStatusDto(
    DateOnly QuotaDateUtc,
    int DailyLimit,
    int SafetyThreshold,
    int UsedCount,
    int ReservedCount,
    int RemainingCount,
    double PercentageUsage,
    bool IsSafetyThresholdReached,
    bool IsLimitReached);

public sealed record QuotaReservationResult(
    bool Granted,
    string? ReservationId,
    string? Reason = null);

public interface IProviderQuotaMonitor
{
    Task<QuotaReservationResult> TryReserveAsync(Guid emailRequestId, CancellationToken cancellationToken = default);
    Task CommitAsync(string reservationId, CancellationToken cancellationToken = default);
    Task ReleaseAsync(string reservationId, CancellationToken cancellationToken = default);
    Task HoldForAmbiguousAsync(string reservationId, CancellationToken cancellationToken = default);
    Task<QuotaStatusDto> GetCurrentStatusAsync(CancellationToken cancellationToken = default);
}
