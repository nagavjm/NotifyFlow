using Microsoft.EntityFrameworkCore;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Domain.Enums;
using NotifyFlow.Email.Infrastructure.Persistence;

namespace NotifyFlow.Email.Infrastructure.Services;

public sealed class AdminDashboardService : IAdminDashboardService
{
    private readonly EmailDbContext _dbContext;
    private readonly IProviderQuotaMonitor _quotaMonitor;
    private readonly IServiceBusDlqService _dlqService;

    public AdminDashboardService(
        EmailDbContext dbContext,
        IProviderQuotaMonitor quotaMonitor,
        IServiceBusDlqService dlqService)
    {
        _dbContext = dbContext;
        _quotaMonitor = quotaMonitor;
        _dlqService = dlqService;
    }

    public async Task<DashboardMetricsDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var grouped = await _dbContext.EmailRequests
            .AsNoTracking()
            .GroupBy(e => e.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int CountFor(EmailStatus status) => grouped.FirstOrDefault(g => g.Status == status)?.Count ?? 0;

        var quota = await _quotaMonitor.GetCurrentStatusAsync(cancellationToken);
        var dlq = await _dlqService.PeekDeadLettersAsync(100, cancellationToken);

        return new DashboardMetricsDto(
            grouped.Sum(g => g.Count),
            CountFor(EmailStatus.Submitted),
            CountFor(EmailStatus.Delivered),
            CountFor(EmailStatus.Pending),
            CountFor(EmailStatus.Processing),
            CountFor(EmailStatus.Failed),
            CountFor(EmailStatus.Unknown),
            CountFor(EmailStatus.Bounced),
            CountFor(EmailStatus.Deferred),
            CountFor(EmailStatus.ManualReview),
            dlq.Count,
            quota);
    }
}
