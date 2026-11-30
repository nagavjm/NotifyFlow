using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Domain.Entities;
using NotifyFlow.Email.Domain.Enums;
using NotifyFlow.Email.Infrastructure.Persistence;
using NotifyFlow.Messaging.Contracts.Constants;
using NotifyFlow.Messaging.Contracts.Events;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;

namespace NotifyFlow.Email.Infrastructure.Messaging;

public sealed class IdempotentEmailEventHandler : IEmailEventHandler
{
    private static readonly ResiliencePropertyKey<int> PollyRetryCountKey = new("PollyRetryCount");
    private readonly EmailDbContext _dbContext;
    private readonly ITemplateEngine _templateEngine;
    private readonly IEmailProvider _emailProvider;
    private readonly IProviderQuotaMonitor _quotaMonitor;
    private readonly ILogger<IdempotentEmailEventHandler> _logger;
    private readonly ResiliencePipeline<EmailSendResult> _resiliencePipeline;

    public IdempotentEmailEventHandler(
        EmailDbContext dbContext,
        ITemplateEngine templateEngine,
        IEmailProvider emailProvider,
        IProviderQuotaMonitor quotaMonitor,
        ILogger<IdempotentEmailEventHandler> logger)
    {
        _dbContext = dbContext;
        _templateEngine = templateEngine;
        _emailProvider = emailProvider;
        _quotaMonitor = quotaMonitor;
        _logger = logger;

        _resiliencePipeline = new ResiliencePipelineBuilder<EmailSendResult>()
            .AddRetry(new RetryStrategyOptions<EmailSendResult>
            {
                MaxRetryAttempts = 2,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                Delay = TimeSpan.FromSeconds(1),
                ShouldHandle = new PredicateBuilder<EmailSendResult>()
                    .HandleResult(r => r.Outcome is ProviderOutcomeType.TransientFailure or ProviderOutcomeType.RateLimited),
                DelayGenerator = args =>
                {
                    if (args.Outcome.Result?.RetryAfterSeconds is { } retryAfter and > 0)
                    {
                        return ValueTask.FromResult<TimeSpan?>(TimeSpan.FromSeconds(Math.Min(retryAfter, 30)));
                    }
                    return ValueTask.FromResult<TimeSpan?>(null);
                },
                OnRetry = args =>
                {
                    var current = args.Context.Properties.TryGetValue(PollyRetryCountKey, out var count) ? count : 0;
                    args.Context.Properties.Set(PollyRetryCountKey, current + 1);
                    return ValueTask.CompletedTask;
                }
            })
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions<EmailSendResult>
            {
                FailureRatio = 0.5,
                MinimumThroughput = 10,
                SamplingDuration = TimeSpan.FromSeconds(30),
                BreakDuration = TimeSpan.FromSeconds(30),
                ShouldHandle = new PredicateBuilder<EmailSendResult>()
                    .HandleResult(r => r.Outcome is ProviderOutcomeType.TransientFailure or ProviderOutcomeType.RateLimited)
            })
            .Build();
    }

    public async Task<EmailHandlingResult> HandleAsync(
        EmailRequestedEvent @event,
        string messageId,
        int deliveryCount,
        CancellationToken cancellationToken = default)
    {
        // 1. Application-level idempotency check
        var alreadyProcessed = await _dbContext.ProcessedMessages
            .AnyAsync(p => p.MessageId == messageId && p.ConsumerName == MessagingConstants.EmailSubscription, cancellationToken);

        if (alreadyProcessed)
        {
            _logger.LogInformation("Duplicate message {MessageId} detected; completing without reprocessing.", messageId);
            return new EmailHandlingResult(MessageDisposition.Complete, "DuplicateSkipped");
        }

        // 2. Validate event payload
        if (string.IsNullOrWhiteSpace(@event.RecipientEmail) ||
            string.IsNullOrWhiteSpace(@event.TemplateCode) ||
            string.IsNullOrWhiteSpace(@event.EmailRequestId))
        {
            return new EmailHandlingResult(
                MessageDisposition.DeadLetter,
                "InvalidEventPayload",
                "RecipientEmail, TemplateCode, and EmailRequestId are required.");
        }

        // 3. Load active template
        var template = await _dbContext.EmailTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TemplateCode == @event.TemplateCode && t.IsActive, cancellationToken);

        if (template is null)
        {
            return new EmailHandlingResult(
                MessageDisposition.DeadLetter,
                "TemplateNotFound",
                $"No active template found for code '{@event.TemplateCode}'.");
        }

        // 4. Render Scriban template
        RenderedTemplate rendered;
        try
        {
            rendered = _templateEngine.Render(
                template.SubjectTemplate,
                template.HtmlTemplate,
                template.TextTemplate,
                @event.DynamicData);
        }
        catch (Exception ex)
        {
            return new EmailHandlingResult(MessageDisposition.DeadLetter, "TemplateRenderFailed", ex.Message);
        }

        // 5. Load or create EmailRequest
        var emailRequest = await _dbContext.EmailRequests
            .FirstOrDefaultAsync(r => r.EmailRequestId == @event.EmailRequestId, cancellationToken);

        if (emailRequest is null)
        {
            emailRequest = new EmailRequest
            {
                EmailRequestId = @event.EmailRequestId,
                EventId = @event.EventId,
                SourceService = @event.SourceService,
                TemplateCode = @event.TemplateCode,
                RecipientEmail = @event.RecipientEmail,
                DynamicDataJson = JsonSerializer.Serialize(@event.DynamicData),
                RenderedSubject = rendered.Subject,
                RenderedHtml = rendered.HtmlBody,
                RenderedText = rendered.TextBody,
                Status = EmailStatus.Pending,
                CorrelationId = @event.CorrelationId,
                CreatedAtUtc = @event.CreatedAtUtc
            };
            _dbContext.EmailRequests.Add(emailRequest);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        // 6. Reserve daily quota atomically (defer if limit reached)
        var quota = await _quotaMonitor.TryReserveAsync(emailRequest.Id, cancellationToken);
        if (!quota.Granted || quota.ReservationId is null)
        {
            emailRequest.Status = EmailStatus.Deferred;
            emailRequest.LastError = quota.Reason;
            emailRequest.UpdatedAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
            return new EmailHandlingResult(MessageDisposition.Abandon, "QuotaLimitReached", quota.Reason);
        }

        // 7. Persist Sending attempt BEFORE calling external provider
        emailRequest.Status = EmailStatus.Processing;
        emailRequest.RenderedSubject = rendered.Subject;
        emailRequest.RenderedHtml = rendered.HtmlBody;
        emailRequest.RenderedText = rendered.TextBody;
        emailRequest.UpdatedAtUtc = DateTime.UtcNow;

        var attemptId = Guid.NewGuid().ToString("N");
        var attempt = new EmailProviderAttempt
        {
            AttemptId = attemptId,
            EmailRequestId = emailRequest.Id,
            ProviderName = _emailProvider.ProviderName,
            Status = AttemptStatus.Sending,
            CorrelationId = @event.CorrelationId,
            StartedAtUtc = DateTime.UtcNow
        };
        _dbContext.EmailProviderAttempts.Add(attempt);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // 8. Call Email Provider through Polly retry + circuit breaker
        var resilienceContext = ResilienceContextPool.Shared.Get(cancellationToken);
        EmailSendResult sendResult;
        try
        {
            sendResult = await _resiliencePipeline.ExecuteAsync(
                async ctx => await _emailProvider.SendAsync(new EmailSendRequest(
                    emailRequest.EmailRequestId,
                    attemptId,
                    emailRequest.RecipientEmail,
                    rendered.Subject,
                    rendered.HtmlBody,
                    rendered.TextBody,
                    emailRequest.SourceService,
                    emailRequest.CorrelationId), ctx.CancellationToken),
                resilienceContext);
        }
        catch (BrokenCircuitException ex)
        {
            var circuitRetries = resilienceContext.Properties.TryGetValue(PollyRetryCountKey, out var cr) ? cr : 0;
            ResilienceContextPool.Shared.Return(resilienceContext);
            await _quotaMonitor.ReleaseAsync(quota.ReservationId, cancellationToken);
            attempt.Status = AttemptStatus.TransientFailed;
            attempt.CompletedAtUtc = DateTime.UtcNow;
            attempt.ErrorMessage = ex.Message;
            emailRequest.Status = EmailStatus.Deferred;
            emailRequest.RetryCount += circuitRetries + 1;
            emailRequest.LastError = "Circuit breaker open for email provider.";
            await _dbContext.SaveChangesAsync(cancellationToken);
            return new EmailHandlingResult(MessageDisposition.Abandon, "CircuitBreakerOpen", ex.Message);
        }

        var pollyRetries = resilienceContext.Properties.TryGetValue(PollyRetryCountKey, out var retries) ? retries : 0;
        ResilienceContextPool.Shared.Return(resilienceContext);
        if (pollyRetries > 0)
        {
            emailRequest.RetryCount += pollyRetries;
        }

        attempt.CompletedAtUtc = DateTime.UtcNow;
        attempt.HttpStatusCode = sendResult.HttpStatusCode;
        attempt.ProviderMessageId = sendResult.ProviderMessageId;
        attempt.ResponseMetadataJson = sendResult.RawResponse;
        attempt.ErrorMessage = sendResult.ErrorMessage;

        switch (sendResult.Outcome)
        {
            case ProviderOutcomeType.Succeeded:
                await _quotaMonitor.CommitAsync(quota.ReservationId, cancellationToken);
                attempt.Status = AttemptStatus.Succeeded;
                emailRequest.Status = EmailStatus.Submitted;
                emailRequest.ProviderMessageId = sendResult.ProviderMessageId;
                emailRequest.SubmittedAtUtc = DateTime.UtcNow;
                emailRequest.UpdatedAtUtc = DateTime.UtcNow;

                _dbContext.ProcessedMessages.Add(new ProcessedMessage
                {
                    MessageId = messageId,
                    ConsumerName = MessagingConstants.EmailSubscription,
                    ProcessedAtUtc = DateTime.UtcNow
                });
                _dbContext.EmailAuditLogs.Add(new EmailAuditLog
                {
                    EmailRequestId = emailRequest.Id,
                    Action = "Submitted",
                    PreviousStatus = EmailStatus.Processing.ToString(),
                    NewStatus = EmailStatus.Submitted.ToString(),
                    Notes = $"Submitted via {sendResult.ProviderName} ({sendResult.ProviderMessageId})",
                    CorrelationId = emailRequest.CorrelationId
                });
                await _dbContext.SaveChangesAsync(cancellationToken);
                return new EmailHandlingResult(MessageDisposition.Complete);

            case ProviderOutcomeType.Ambiguous:
                // Never release quota or blindly resend on ambiguous outcome
                await _quotaMonitor.HoldForAmbiguousAsync(quota.ReservationId, cancellationToken);
                attempt.Status = AttemptStatus.Ambiguous;
                emailRequest.Status = EmailStatus.Unknown;
                emailRequest.LastError = sendResult.ErrorMessage;
                emailRequest.UpdatedAtUtc = DateTime.UtcNow;

                _dbContext.ProcessedMessages.Add(new ProcessedMessage
                {
                    MessageId = messageId,
                    ConsumerName = MessagingConstants.EmailSubscription,
                    ProcessedAtUtc = DateTime.UtcNow
                });
                _dbContext.EmailAuditLogs.Add(new EmailAuditLog
                {
                    EmailRequestId = emailRequest.Id,
                    Action = "MarkedUnknown",
                    PreviousStatus = EmailStatus.Processing.ToString(),
                    NewStatus = EmailStatus.Unknown.ToString(),
                    Notes = sendResult.ErrorMessage,
                    CorrelationId = emailRequest.CorrelationId
                });
                await _dbContext.SaveChangesAsync(cancellationToken);
                return new EmailHandlingResult(MessageDisposition.Complete, "AmbiguousOutcome");

            case ProviderOutcomeType.PermanentFailure:
                await _quotaMonitor.ReleaseAsync(quota.ReservationId, cancellationToken);
                attempt.Status = AttemptStatus.PermanentFailed;
                emailRequest.Status = EmailStatus.Failed;
                emailRequest.LastError = sendResult.ErrorMessage;
                emailRequest.UpdatedAtUtc = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(cancellationToken);
                return new EmailHandlingResult(MessageDisposition.DeadLetter, "PermanentProviderFailure", sendResult.ErrorMessage);

            default:
                await _quotaMonitor.ReleaseAsync(quota.ReservationId, cancellationToken);
                attempt.Status = AttemptStatus.TransientFailed;
                emailRequest.Status = EmailStatus.Deferred;
                emailRequest.RetryCount += 1;
                emailRequest.LastError = sendResult.ErrorMessage;
                emailRequest.UpdatedAtUtc = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(cancellationToken);
                return new EmailHandlingResult(MessageDisposition.Abandon, "TransientProviderFailure", sendResult.ErrorMessage);
        }
    }
}
