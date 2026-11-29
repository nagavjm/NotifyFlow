using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Domain.Entities;
using NotifyFlow.Email.Domain.Enums;
using NotifyFlow.Email.Infrastructure.Persistence;
using NotifyFlow.Messaging.Contracts.Constants;
using NotifyFlow.Messaging.Contracts.Events;

namespace NotifyFlow.Email.Infrastructure.Messaging;

public sealed class IdempotentEmailEventHandler : IEmailEventHandler
{
    private readonly EmailDbContext _dbContext;
    private readonly ITemplateEngine _templateEngine;
    private readonly IEmailProvider _emailProvider;
    private readonly ILogger<IdempotentEmailEventHandler> _logger;

    public IdempotentEmailEventHandler(
        EmailDbContext dbContext,
        ITemplateEngine templateEngine,
        IEmailProvider emailProvider,
        ILogger<IdempotentEmailEventHandler> logger)
    {
        _dbContext = dbContext;
        _templateEngine = templateEngine;
        _emailProvider = emailProvider;
        _logger = logger;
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
                Status = EmailStatus.Processing,
                CorrelationId = @event.CorrelationId,
                CreatedAtUtc = @event.CreatedAtUtc
            };
            _dbContext.EmailRequests.Add(emailRequest);
        }
        else
        {
            emailRequest.Status = EmailStatus.Processing;
            emailRequest.RenderedSubject = rendered.Subject;
            emailRequest.RenderedHtml = rendered.HtmlBody;
            emailRequest.RenderedText = rendered.TextBody;
            emailRequest.UpdatedAtUtc = DateTime.UtcNow;
        }

        // 6. Persist Sending attempt BEFORE calling external provider
        var attemptId = Guid.NewGuid().ToString("N");
        var attempt = new EmailProviderAttempt
        {
            AttemptId = attemptId,
            EmailRequest = emailRequest,
            ProviderName = _emailProvider.ProviderName,
            Status = AttemptStatus.Sending,
            CorrelationId = @event.CorrelationId,
            StartedAtUtc = DateTime.UtcNow
        };
        _dbContext.EmailProviderAttempts.Add(attempt);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // 7. Call Email Provider
        var sendResult = await _emailProvider.SendAsync(new EmailSendRequest(
            emailRequest.EmailRequestId,
            attemptId,
            emailRequest.RecipientEmail,
            rendered.Subject,
            rendered.HtmlBody,
            rendered.TextBody,
            emailRequest.SourceService,
            emailRequest.CorrelationId), cancellationToken);

        attempt.CompletedAtUtc = DateTime.UtcNow;
        attempt.HttpStatusCode = sendResult.HttpStatusCode;
        attempt.ProviderMessageId = sendResult.ProviderMessageId;
        attempt.ResponseMetadataJson = sendResult.RawResponse;
        attempt.ErrorMessage = sendResult.ErrorMessage;

        switch (sendResult.Outcome)
        {
            case ProviderOutcomeType.Succeeded:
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
                    EmailRequest = emailRequest,
                    Action = "Submitted",
                    PreviousStatus = EmailStatus.Processing.ToString(),
                    NewStatus = EmailStatus.Submitted.ToString(),
                    Notes = $"Submitted via {sendResult.ProviderName} ({sendResult.ProviderMessageId})",
                    CorrelationId = emailRequest.CorrelationId
                });
                await _dbContext.SaveChangesAsync(cancellationToken);
                return new EmailHandlingResult(MessageDisposition.Complete);

            case ProviderOutcomeType.Ambiguous:
                // Never blindly resend on ambiguous outcome; mark Unknown and await webhook/reconciliation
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
                    EmailRequest = emailRequest,
                    Action = "MarkedUnknown",
                    PreviousStatus = EmailStatus.Processing.ToString(),
                    NewStatus = EmailStatus.Unknown.ToString(),
                    Notes = sendResult.ErrorMessage,
                    CorrelationId = emailRequest.CorrelationId
                });
                await _dbContext.SaveChangesAsync(cancellationToken);
                return new EmailHandlingResult(MessageDisposition.Complete, "AmbiguousOutcome");

            case ProviderOutcomeType.PermanentFailure:
                attempt.Status = AttemptStatus.PermanentFailed;
                emailRequest.Status = EmailStatus.Failed;
                emailRequest.LastError = sendResult.ErrorMessage;
                emailRequest.UpdatedAtUtc = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(cancellationToken);
                return new EmailHandlingResult(MessageDisposition.DeadLetter, "PermanentProviderFailure", sendResult.ErrorMessage);

            default: // TransientFailure or RateLimited
                attempt.Status = AttemptStatus.TransientFailed;
                emailRequest.RetryCount += 1;
                emailRequest.LastError = sendResult.ErrorMessage;
                emailRequest.UpdatedAtUtc = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(cancellationToken);
                return new EmailHandlingResult(MessageDisposition.Abandon, "TransientProviderFailure", sendResult.ErrorMessage);
        }
    }
}
