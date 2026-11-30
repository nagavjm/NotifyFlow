using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NotifyFlow.Common.Exceptions;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Domain.Entities;
using NotifyFlow.Email.Domain.Enums;
using NotifyFlow.Email.Infrastructure.Persistence;

namespace NotifyFlow.Email.Infrastructure.Reconciliation;

public sealed class UnknownReconciliationService : IUnknownReconciliationService
{
    private readonly EmailDbContext _dbContext;
    private readonly IEmailProvider _emailProvider;
    private readonly IProviderQuotaMonitor _quotaMonitor;
    private readonly ILogger<UnknownReconciliationService> _logger;

    public UnknownReconciliationService(
        EmailDbContext dbContext,
        IEmailProvider emailProvider,
        IProviderQuotaMonitor quotaMonitor,
        ILogger<UnknownReconciliationService> logger)
    {
        _dbContext = dbContext;
        _emailProvider = emailProvider;
        _quotaMonitor = quotaMonitor;
        _logger = logger;
    }

    public async Task<int> RecoverStuckSendingAttemptsAsync(TimeSpan stuckThreshold, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - stuckThreshold;
        var stuckAttempts = await _dbContext.EmailProviderAttempts
            .Include(a => a.EmailRequest)
            .Where(a => a.Status == AttemptStatus.Sending && a.StartedAtUtc < cutoff)
            .ToListAsync(cancellationToken);

        foreach (var attempt in stuckAttempts)
        {
            attempt.Status = AttemptStatus.Recovered;
            attempt.CompletedAtUtc = DateTime.UtcNow;
            attempt.ErrorMessage = "Recovered after worker crash/timeout while in Sending state.";

            if (attempt.EmailRequest.Status == EmailStatus.Processing)
            {
                attempt.EmailRequest.Status = EmailStatus.Unknown;
                attempt.EmailRequest.LastError = attempt.ErrorMessage;
                attempt.EmailRequest.UpdatedAtUtc = DateTime.UtcNow;

                _dbContext.EmailAuditLogs.Add(new EmailAuditLog
                {
                    EmailRequestId = attempt.EmailRequest.Id,
                    Action = "CrashRecoveryMarkedUnknown",
                    PreviousStatus = EmailStatus.Processing.ToString(),
                    NewStatus = EmailStatus.Unknown.ToString(),
                    Actor = "ReconciliationWorker",
                    Notes = attempt.ErrorMessage,
                    CorrelationId = attempt.CorrelationId
                });
            }
        }

        if (stuckAttempts.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogWarning("Recovered {Count} stuck Sending attempts into Unknown status.", stuckAttempts.Count);
        }

        return stuckAttempts.Count;
    }

    public async Task<int> EscalateUnresolvedUnknownsAsync(TimeSpan unknownGracePeriod, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - unknownGracePeriod;
        var unresolved = await _dbContext.EmailRequests
            .Where(r => r.Status == EmailStatus.Unknown && (r.UpdatedAtUtc ?? r.CreatedAtUtc) < cutoff)
            .ToListAsync(cancellationToken);

        foreach (var req in unresolved)
        {
            req.Status = EmailStatus.ManualReview;
            req.UpdatedAtUtc = DateTime.UtcNow;

            _dbContext.EmailAuditLogs.Add(new EmailAuditLog
            {
                EmailRequestId = req.Id,
                Action = "EscalatedToManualReview",
                PreviousStatus = EmailStatus.Unknown.ToString(),
                NewStatus = EmailStatus.ManualReview.ToString(),
                Actor = "ReconciliationWorker",
                Notes = "No webhook reconciliation received within grace period.",
                CorrelationId = req.CorrelationId
            });
        }

        if (unresolved.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogWarning("Escalated {Count} unresolved Unknown emails to ManualReview.", unresolved.Count);
        }

        return unresolved.Count;
    }

    public async Task<IReadOnlyList<UnknownEmailDto>> GetUnknownAndManualReviewAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.EmailRequests
            .AsNoTracking()
            .Where(r => r.Status == EmailStatus.Unknown || r.Status == EmailStatus.ManualReview)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new UnknownEmailDto(
                r.Id,
                r.EmailRequestId,
                r.SourceService,
                r.TemplateCode,
                r.RecipientEmail,
                r.Status.ToString(),
                r.ProviderMessageId,
                r.LastError,
                r.CreatedAtUtc,
                r.UpdatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<ManualResendResult> ControlledResendAsync(
        Guid emailRequestId,
        ManualResendRequest request,
        string actor,
        CancellationToken cancellationToken = default)
    {
        if (!request.AcknowledgeDuplicateRisk)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["AcknowledgeDuplicateRisk"] = ["Duplicate-risk acknowledgement is required before resending an Unknown/ManualReview email."]
            });
        }

        var emailRequest = await _dbContext.EmailRequests
            .FirstOrDefaultAsync(r => r.Id == emailRequestId, cancellationToken)
            ?? throw new NotFoundException("EmailRequest", emailRequestId);

        var quota = await _quotaMonitor.TryReserveAsync(emailRequest.Id, cancellationToken);
        if (!quota.Granted || quota.ReservationId is null)
        {
            return new ManualResendResult(false, emailRequest.Status.ToString(), emailRequest.ProviderMessageId, quota.Reason);
        }

        var attemptId = Guid.NewGuid().ToString("N");
        var attempt = new EmailProviderAttempt
        {
            AttemptId = attemptId,
            EmailRequestId = emailRequest.Id,
            ProviderName = _emailProvider.ProviderName,
            Status = AttemptStatus.Sending,
            CorrelationId = emailRequest.CorrelationId,
            StartedAtUtc = DateTime.UtcNow
        };
        _dbContext.EmailProviderAttempts.Add(attempt);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var sendResult = await _emailProvider.SendAsync(new EmailSendRequest(
            emailRequest.EmailRequestId,
            attemptId,
            emailRequest.RecipientEmail,
            emailRequest.RenderedSubject ?? "(No Subject)",
            emailRequest.RenderedHtml ?? string.Empty,
            emailRequest.RenderedText,
            emailRequest.SourceService,
            emailRequest.CorrelationId), cancellationToken);

        attempt.CompletedAtUtc = DateTime.UtcNow;
        attempt.HttpStatusCode = sendResult.HttpStatusCode;
        attempt.ProviderMessageId = sendResult.ProviderMessageId;
        attempt.ErrorMessage = sendResult.ErrorMessage;

        var previousStatus = emailRequest.Status.ToString();
        if (sendResult.Outcome == ProviderOutcomeType.Succeeded)
        {
            attempt.Status = AttemptStatus.Succeeded;
            emailRequest.Status = EmailStatus.Submitted;
            emailRequest.ProviderMessageId = sendResult.ProviderMessageId;
            emailRequest.SubmittedAtUtc = DateTime.UtcNow;
            await _quotaMonitor.CommitAsync(quota.ReservationId, cancellationToken);
        }
        else if (sendResult.Outcome == ProviderOutcomeType.Ambiguous)
        {
            attempt.Status = AttemptStatus.Ambiguous;
            emailRequest.Status = EmailStatus.Unknown;
            await _quotaMonitor.HoldForAmbiguousAsync(quota.ReservationId, cancellationToken);
        }
        else
        {
            attempt.Status = AttemptStatus.PermanentFailed;
            emailRequest.Status = EmailStatus.Failed;
            await _quotaMonitor.ReleaseAsync(quota.ReservationId, cancellationToken);
        }

        emailRequest.RetryCount += 1;
        emailRequest.UpdatedAtUtc = DateTime.UtcNow;
        _dbContext.EmailAuditLogs.Add(new EmailAuditLog
        {
            EmailRequestId = emailRequest.Id,
            Action = "ManualResendWithDuplicateRiskAck",
            PreviousStatus = previousStatus,
            NewStatus = emailRequest.Status.ToString(),
            Actor = actor,
            Notes = request.Reason ?? "Operator acknowledged duplicate-risk warning and triggered resend.",
            CorrelationId = emailRequest.CorrelationId
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return new ManualResendResult(
            sendResult.Outcome == ProviderOutcomeType.Succeeded,
            emailRequest.Status.ToString(),
            sendResult.ProviderMessageId,
            sendResult.ErrorMessage);
    }
}
