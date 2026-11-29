namespace NotifyFlow.Email.Application.Interfaces;

public sealed record DashboardMetricsDto(
    int TotalEmails,
    int Submitted,
    int Delivered,
    int Pending,
    int Processing,
    int Failed,
    int Unknown,
    int Bounced,
    int Deferred,
    int ManualReview,
    int DlqCount,
    QuotaStatusDto Quota);

public interface IAdminDashboardService
{
    Task<DashboardMetricsDto> GetDashboardAsync(CancellationToken cancellationToken = default);
}
