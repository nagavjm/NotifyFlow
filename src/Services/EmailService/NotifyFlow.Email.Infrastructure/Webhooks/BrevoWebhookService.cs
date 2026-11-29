using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Domain.Entities;
using NotifyFlow.Email.Domain.Enums;
using NotifyFlow.Email.Infrastructure.Persistence;

namespace NotifyFlow.Email.Infrastructure.Webhooks;

public sealed class BrevoWebhookService : IBrevoWebhookService
{
    private readonly EmailDbContext _dbContext;
    private readonly IProviderQuotaMonitor _quotaMonitor;
    private readonly ILogger<BrevoWebhookService> _logger;

    public BrevoWebhookService(
        EmailDbContext dbContext,
        IProviderQuotaMonitor quotaMonitor,
        ILogger<BrevoWebhookService> logger)
    {
        _dbContext = dbContext;
        _quotaMonitor = quotaMonitor;
        _logger = logger;
    }

    public async Task<bool> IngestAsync(string rawJson, BrevoWebhookPayload payload, CancellationToken cancellationToken = default)
    {
        var eventTimestamp = payload.TsEpoch.HasValue
            ? DateTimeOffset.FromUnixTimeSeconds(payload.TsEpoch.Value).UtcDateTime
            : DateTime.TryParse(payload.Date, out var parsedDate) ? parsedDate.ToUniversalTime() : DateTime.UtcNow;

        var providerEventId = ComputeEventId(payload.Event, payload.MessageId, payload.Email, eventTimestamp);

        var exists = await _dbContext.EmailProviderEvents
            .AnyAsync(e => e.ProviderEventId == providerEventId, cancellationToken);

        if (exists)
        {
            _logger.LogInformation("Duplicate Brevo webhook event {ProviderEventId} ignored.", providerEventId);
            return false;
        }

        _dbContext.EmailProviderEvents.Add(new EmailProviderEvent
        {
            ProviderEventId = providerEventId,
            ProviderName = "Brevo",
            EventType = payload.Event,
            ProviderMessageId = payload.MessageId,
            EmailRequestId = payload.Tags?.FirstOrDefault(),
            RecipientEmail = payload.Email,
            EventTimestampUtc = eventTimestamp,
            RawPayloadJson = rawJson,
            IsProcessed = false,
            ReceivedAtUtc = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int> ProcessPendingEventsAsync(int batchSize = 50, CancellationToken cancellationToken = default)
    {
        var pending = await _dbContext.EmailProviderEvents
            .Where(e => !e.IsProcessed)
            .OrderBy(e => e.EventTimestampUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        foreach (var ev in pending)
        {
            try
            {
                var emailRequest = await CorrelateEmailRequestAsync(ev, cancellationToken);
                if (emailRequest is not null)
                {
                    // Out-of-order protection: an older event must not overwrite a newer status
                    if (emailRequest.LastEventOccurredAtUtc.HasValue &&
                        ev.EventTimestampUtc < emailRequest.LastEventOccurredAtUtc.Value)
                    {
                        _logger.LogInformation(
                            "Out-of-order webhook event {EventType} ({EventTs}) skipped for {EmailRequestId} (LastEvent={LastTs}).",
                            ev.EventType, ev.EventTimestampUtc, emailRequest.EmailRequestId, emailRequest.LastEventOccurredAtUtc);
                    }
                    else
                    {
                        var previousStatus = emailRequest.Status;
                        var mappedStatus = MapBrevoEventToStatus(ev.EventType);

                        if (mappedStatus.HasValue)
                        {
                            emailRequest.Status = mappedStatus.Value;
                            emailRequest.LastEventOccurredAtUtc = ev.EventTimestampUtc;
                            emailRequest.UpdatedAtUtc = DateTime.UtcNow;

                            if (!string.IsNullOrWhiteSpace(ev.ProviderMessageId) && string.IsNullOrWhiteSpace(emailRequest.ProviderMessageId))
                            {
                                emailRequest.ProviderMessageId = ev.ProviderMessageId;
                            }

                            if (mappedStatus.Value == EmailStatus.Delivered)
                            {
                                emailRequest.DeliveredAtUtc = ev.EventTimestampUtc;
                            }

                            // Reconcile any held ambiguous quota reservation
                            var heldReservation = await _dbContext.EmailQuotaReservations
                                .FirstOrDefaultAsync(r => r.EmailRequestId == emailRequest.Id && r.Status == "AmbiguousHeld", cancellationToken);
                            if (heldReservation is not null)
                            {
                                await _quotaMonitor.CommitAsync(heldReservation.ReservationId, cancellationToken);
                            }

                            _dbContext.EmailAuditLogs.Add(new EmailAuditLog
                            {
                                EmailRequestId = emailRequest.Id,
                                Action = $"Webhook:{ev.EventType}",
                                PreviousStatus = previousStatus.ToString(),
                                NewStatus = emailRequest.Status.ToString(),
                                Actor = "BrevoWebhook",
                                Notes = $"Reconciled from Brevo event {ev.ProviderEventId}",
                                CorrelationId = emailRequest.CorrelationId
                            });
                        }
                    }
                }

                ev.IsProcessed = true;
                ev.ProcessedAtUtc = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                ev.ProcessingError = ex.Message;
                _logger.LogError(ex, "Error processing webhook event {ProviderEventId}", ev.ProviderEventId);
            }
        }

        if (pending.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return pending.Count;
    }

    private async Task<EmailRequest?> CorrelateEmailRequestAsync(EmailProviderEvent ev, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(ev.ProviderMessageId))
        {
            var byMsgId = await _dbContext.EmailRequests
                .FirstOrDefaultAsync(r => r.ProviderMessageId == ev.ProviderMessageId, cancellationToken);
            if (byMsgId is not null) return byMsgId;
        }

        if (!string.IsNullOrWhiteSpace(ev.EmailRequestId))
        {
            return await _dbContext.EmailRequests
                .FirstOrDefaultAsync(r => r.EmailRequestId == ev.EmailRequestId, cancellationToken);
        }

        return null;
    }

    private static EmailStatus? MapBrevoEventToStatus(string eventType) => eventType.Trim().ToLowerInvariant() switch
    {
        "request" => EmailStatus.Submitted,
        "delivered" => EmailStatus.Delivered,
        "deferred" => EmailStatus.Deferred,
        "soft_bounce" or "hard_bounce" => EmailStatus.Bounced,
        "invalid_email" or "blocked" or "spam" or "error" => EmailStatus.Failed,
        _ => null
    };

    private static string ComputeEventId(string eventType, string? messageId, string? email, DateTime timestampUtc)
    {
        var raw = $"{eventType}|{messageId}|{email}|{timestampUtc:O}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash)[..32];
    }
}
