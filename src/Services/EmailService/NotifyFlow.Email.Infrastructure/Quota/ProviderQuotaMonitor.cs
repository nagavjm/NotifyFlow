using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Domain.Entities;
using NotifyFlow.Email.Infrastructure.Persistence;

namespace NotifyFlow.Email.Infrastructure.Quota;

public sealed class QuotaOptions
{
    public const string SectionName = "Quota";

    public int DailyEmailLimit { get; set; } = 300;
    public int SafetyThreshold { get; set; } = 270;
}

public sealed class ProviderQuotaMonitor : IProviderQuotaMonitor
{
    private static readonly SemaphoreSlim InMemoryLock = new(1, 1);
    private readonly EmailDbContext _dbContext;
    private readonly QuotaOptions _options;
    private readonly ILogger<ProviderQuotaMonitor> _logger;

    public ProviderQuotaMonitor(
        EmailDbContext dbContext,
        IOptions<QuotaOptions> options,
        ILogger<ProviderQuotaMonitor> logger)
    {
        _dbContext = dbContext;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<QuotaReservationResult> TryReserveAsync(Guid emailRequestId, CancellationToken cancellationToken = default)
    {
        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        const int maxConcurrencyRetries = 5;

        await InMemoryLock.WaitAsync(cancellationToken);
        try
        {
            for (var attempt = 0; attempt < maxConcurrencyRetries; attempt++)
            {
                var quota = await GetOrCreateQuotaAsync(todayUtc, cancellationToken);
                var totalAllocated = quota.UsedCount + quota.ReservedCount;

                if (totalAllocated >= quota.DailyLimit)
                {
                    _logger.LogCritical("QUOTA ALERT 100%: Daily email limit {DailyLimit} reached for {QuotaDateUtc}.",
                        quota.DailyLimit, todayUtc);
                    return new QuotaReservationResult(false, null, "Daily email quota limit reached.");
                }

                quota.ReservedCount += 1;
                quota.UpdatedAtUtc = DateTime.UtcNow;

                var reservationId = Guid.NewGuid().ToString("N");
                _dbContext.EmailQuotaReservations.Add(new EmailQuotaReservation
                {
                    ReservationId = reservationId,
                    QuotaDateUtc = todayUtc,
                    EmailRequestId = emailRequestId,
                    Status = "Reserved",
                    CreatedAtUtc = DateTime.UtcNow
                });

                try
                {
                    await _dbContext.SaveChangesAsync(cancellationToken);
                    LogThresholdAlerts(quota);
                    return new QuotaReservationResult(true, reservationId);
                }
                catch (DbUpdateConcurrencyException)
                {
                    _dbContext.ChangeTracker.Clear();
                }
            }

            return new QuotaReservationResult(false, null, "Quota concurrency conflict.");
        }
        finally
        {
            InMemoryLock.Release();
        }
    }

    public async Task CommitAsync(string reservationId, CancellationToken cancellationToken = default)
    {
        await ResolveReservationAsync(reservationId, "Committed", quota =>
        {
            if (quota.ReservedCount > 0) quota.ReservedCount -= 1;
            quota.UsedCount += 1;
        }, cancellationToken);
    }

    public async Task ReleaseAsync(string reservationId, CancellationToken cancellationToken = default)
    {
        await ResolveReservationAsync(reservationId, "Released", quota =>
        {
            if (quota.ReservedCount > 0) quota.ReservedCount -= 1;
        }, cancellationToken);
    }

    public async Task HoldForAmbiguousAsync(string reservationId, CancellationToken cancellationToken = default)
    {
        // Do NOT release quota reservation for an ambiguous delivery outcome!
        var reservation = await _dbContext.EmailQuotaReservations
            .FirstOrDefaultAsync(r => r.ReservationId == reservationId, cancellationToken);

        if (reservation is not null && reservation.Status == "Reserved")
        {
            reservation.Status = "AmbiguousHeld";
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<QuotaStatusDto> GetCurrentStatusAsync(CancellationToken cancellationToken = default)
    {
        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        var quota = await _dbContext.DailyEmailQuota
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.QuotaDateUtc == todayUtc, cancellationToken);

        var limit = quota?.DailyLimit ?? _options.DailyEmailLimit;
        var threshold = quota?.SafetyThreshold ?? _options.SafetyThreshold;
        var used = quota?.UsedCount ?? 0;
        var reserved = quota?.ReservedCount ?? 0;
        var remaining = Math.Max(0, limit - used - reserved);
        var pct = limit > 0 ? Math.Round((used + reserved) * 100.0 / limit, 2) : 0;

        return new QuotaStatusDto(
            todayUtc,
            limit,
            threshold,
            used,
            reserved,
            remaining,
            pct,
            used + reserved >= threshold,
            used + reserved >= limit);
    }

    private async Task ResolveReservationAsync(
        string reservationId,
        string targetStatus,
        Action<DailyEmailQuota> mutateQuota,
        CancellationToken cancellationToken)
    {
        await InMemoryLock.WaitAsync(cancellationToken);
        try
        {
            var reservation = await _dbContext.EmailQuotaReservations
                .FirstOrDefaultAsync(r => r.ReservationId == reservationId, cancellationToken);

            if (reservation is null || (reservation.Status != "Reserved" && reservation.Status != "AmbiguousHeld"))
            {
                return;
            }

            var quota = await GetOrCreateQuotaAsync(reservation.QuotaDateUtc, cancellationToken);
            mutateQuota(quota);
            quota.UpdatedAtUtc = DateTime.UtcNow;

            reservation.Status = targetStatus;
            reservation.ResolvedAtUtc = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            InMemoryLock.Release();
        }
    }

    private async Task<DailyEmailQuota> GetOrCreateQuotaAsync(DateOnly quotaDateUtc, CancellationToken cancellationToken)
    {
        var quota = await _dbContext.DailyEmailQuota
            .FirstOrDefaultAsync(q => q.QuotaDateUtc == quotaDateUtc, cancellationToken);

        if (quota is not null)
        {
            return quota;
        }

        quota = new DailyEmailQuota
        {
            QuotaDateUtc = quotaDateUtc,
            DailyLimit = _options.DailyEmailLimit,
            SafetyThreshold = _options.SafetyThreshold,
            UsedCount = 0,
            ReservedCount = 0,
            UpdatedAtUtc = DateTime.UtcNow
        };
        _dbContext.DailyEmailQuota.Add(quota);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return quota;
    }

    private void LogThresholdAlerts(DailyEmailQuota quota)
    {
        var pct = quota.DailyLimit > 0 ? (quota.UsedCount + quota.ReservedCount) * 100.0 / quota.DailyLimit : 0;
        if (pct >= 100)
        {
            _logger.LogCritical("QUOTA ALERT 100%: {Allocated}/{Limit} emails allocated.", quota.UsedCount + quota.ReservedCount, quota.DailyLimit);
        }
        else if (pct >= 90)
        {
            _logger.LogWarning("QUOTA ALERT 90%: {Allocated}/{Limit} emails allocated.", quota.UsedCount + quota.ReservedCount, quota.DailyLimit);
        }
        else if (pct >= 80)
        {
            _logger.LogWarning("QUOTA ALERT 80%: {Allocated}/{Limit} emails allocated.", quota.UsedCount + quota.ReservedCount, quota.DailyLimit);
        }
    }
}
