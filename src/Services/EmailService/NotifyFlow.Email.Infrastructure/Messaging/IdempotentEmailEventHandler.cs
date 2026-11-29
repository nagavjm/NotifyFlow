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
    private readonly ILogger<IdempotentEmailEventHandler> _logger;

    public IdempotentEmailEventHandler(
        EmailDbContext dbContext,
        ILogger<IdempotentEmailEventHandler> logger)
    {
        _dbContext = dbContext;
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

        // 3. Persist EmailRequest + ProcessedMessage atomically
        var existingRequest = await _dbContext.EmailRequests
            .FirstOrDefaultAsync(r => r.EmailRequestId == @event.EmailRequestId, cancellationToken);

        if (existingRequest is null)
        {
            existingRequest = new EmailRequest
            {
                EmailRequestId = @event.EmailRequestId,
                EventId = @event.EventId,
                SourceService = @event.SourceService,
                TemplateCode = @event.TemplateCode,
                RecipientEmail = @event.RecipientEmail,
                DynamicDataJson = JsonSerializer.Serialize(@event.DynamicData),
                Status = EmailStatus.Pending,
                CorrelationId = @event.CorrelationId,
                CreatedAtUtc = @event.CreatedAtUtc
            };
            _dbContext.EmailRequests.Add(existingRequest);
        }

        _dbContext.ProcessedMessages.Add(new ProcessedMessage
        {
            MessageId = messageId,
            ConsumerName = MessagingConstants.EmailSubscription,
            ProcessedAtUtc = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Accepted EmailRequestedEvent {EventId} (EmailRequestId={EmailRequestId}, Template={TemplateCode})",
            @event.EventId, @event.EmailRequestId, @event.TemplateCode);

        return new EmailHandlingResult(MessageDisposition.Complete);
    }
}
