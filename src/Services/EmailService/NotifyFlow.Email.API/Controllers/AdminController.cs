using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NotifyFlow.Common.Auth;
using NotifyFlow.Email.Application.Interfaces;

namespace NotifyFlow.Email.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminController : ControllerBase
{
    private readonly IAdminDashboardService _dashboardService;
    private readonly IProviderQuotaMonitor _quotaMonitor;
    private readonly IUnknownReconciliationService _reconciliationService;
    private readonly IServiceBusDlqService _dlqService;

    public AdminController(
        IAdminDashboardService dashboardService,
        IProviderQuotaMonitor quotaMonitor,
        IUnknownReconciliationService reconciliationService,
        IServiceBusDlqService dlqService)
    {
        _dashboardService = dashboardService;
        _quotaMonitor = quotaMonitor;
        _reconciliationService = reconciliationService;
        _dlqService = dlqService;
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardMetricsDto>> GetDashboard(CancellationToken cancellationToken)
        => Ok(await _dashboardService.GetDashboardAsync(cancellationToken));

    [HttpGet("quota")]
    public async Task<ActionResult<QuotaStatusDto>> GetQuota(CancellationToken cancellationToken)
        => Ok(await _quotaMonitor.GetCurrentStatusAsync(cancellationToken));

    [HttpGet("unknown")]
    public async Task<ActionResult<IReadOnlyList<UnknownEmailDto>>> GetUnknownEmails(CancellationToken cancellationToken)
        => Ok(await _reconciliationService.GetUnknownAndManualReviewAsync(cancellationToken));

    [HttpPost("unknown/{id:guid}/resend")]
    public async Task<ActionResult<ManualResendResult>> ResendUnknown(
        Guid id,
        [FromBody] ManualResendRequest request,
        CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name ?? "Admin";
        return Ok(await _reconciliationService.ControlledResendAsync(id, request, actor, cancellationToken));
    }

    [HttpGet("dlq")]
    public async Task<ActionResult<IReadOnlyList<DeadLetterMessageDto>>> GetDlqMessages(
        [FromQuery] int maxMessages = 50,
        CancellationToken cancellationToken = default)
        => Ok(await _dlqService.PeekDeadLettersAsync(maxMessages, cancellationToken));

    [HttpPost("dlq/{sequenceNumber:long}/replay")]
    public async Task<IActionResult> ReplayDlqMessage(long sequenceNumber, CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name ?? "Admin";
        var replayed = await _dlqService.ReplayAsync(sequenceNumber, actor, cancellationToken);
        return replayed ? Ok(new { replayed = true, sequenceNumber }) : NotFound();
    }
}
