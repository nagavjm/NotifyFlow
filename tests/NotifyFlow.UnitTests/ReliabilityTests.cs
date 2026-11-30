using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NotifyFlow.Common.Exceptions;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Domain.Entities;
using NotifyFlow.Email.Domain.Enums;
using NotifyFlow.Email.Infrastructure.Messaging;
using NotifyFlow.Email.Infrastructure.Persistence;
using NotifyFlow.Email.Infrastructure.Providers;
using NotifyFlow.Email.Infrastructure.Quota;
using NotifyFlow.Email.Infrastructure.Reconciliation;
using NotifyFlow.Email.Infrastructure.Templates;
using NotifyFlow.Email.Infrastructure.Webhooks;
using NotifyFlow.Messaging.Contracts.Constants;
using NotifyFlow.Messaging.Contracts.Events;

namespace NotifyFlow.UnitTests;

public sealed class ReliabilityTests
{
    private static EmailDbContext CreateDb(string name)
    {
        var options = new DbContextOptionsBuilder<EmailDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new EmailDbContext(options);
    }

    [Fact]
    public async Task QuotaMonitor_DailyLimitReached_RejectsFurtherReservations()
    {
        await using var db = CreateDb(nameof(QuotaMonitor_DailyLimitReached_RejectsFurtherReservations));
        var monitor = new ProviderQuotaMonitor(
            db,
            Options.Create(new QuotaOptions { DailyEmailLimit = 2, SafetyThreshold = 1 }),
            NullLogger<ProviderQuotaMonitor>.Instance);

        var r1 = await monitor.TryReserveAsync(Guid.NewGuid());
        var r2 = await monitor.TryReserveAsync(Guid.NewGuid());
        var r3 = await monitor.TryReserveAsync(Guid.NewGuid());

        Assert.True(r1.Granted);
        Assert.True(r2.Granted);
        Assert.False(r3.Granted);
        Assert.Equal("Daily email quota limit reached.", r3.Reason);
    }

    [Fact]
    public async Task QuotaMonitor_AmbiguousOutcome_DoesNotReleaseReservedQuota()
    {
        await using var db = CreateDb(nameof(QuotaMonitor_AmbiguousOutcome_DoesNotReleaseReservedQuota));
        var monitor = new ProviderQuotaMonitor(
            db,
            Options.Create(new QuotaOptions { DailyEmailLimit = 10, SafetyThreshold = 8 }),
            NullLogger<ProviderQuotaMonitor>.Instance);

        var r1 = await monitor.TryReserveAsync(Guid.NewGuid());
        await monitor.HoldForAmbiguousAsync(r1.ReservationId!);

        var status = await monitor.GetCurrentStatusAsync();
        Assert.Equal(1, status.ReservedCount);
        Assert.Equal(9, status.RemainingCount);
    }

    [Fact]
    public async Task BrevoWebhookService_DuplicateAndOutOfOrderEvents_HandledSafely()
    {
        await using var db = CreateDb(nameof(BrevoWebhookService_DuplicateAndOutOfOrderEvents_HandledSafely));
        var emailReq = new EmailRequest
        {
            EmailRequestId = "req-wh-1",
            EventId = "evt-wh-1",
            SourceService = "EmployeeService",
            TemplateCode = "EMPLOYEE_WELCOME",
            RecipientEmail = "user@gmail.com",
            ProviderMessageId = "<msg-wh-1>",
            Status = EmailStatus.Unknown,
            CorrelationId = "corr-wh-1"
        };
        db.EmailRequests.Add(emailReq);
        await db.SaveChangesAsync();

        var quota = new ProviderQuotaMonitor(db, Options.Create(new QuotaOptions()), NullLogger<ProviderQuotaMonitor>.Instance);
        var webhook = new BrevoWebhookService(db, quota, NullLogger<BrevoWebhookService>.Instance);

        var t2 = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var t1 = t2 - 60;

        // Newer Delivered event arrives first
        var ingested1 = await webhook.IngestAsync("{}", new BrevoWebhookPayload("delivered", "user@gmail.com", "<msg-wh-1>", t2, null, null, null));
        // Duplicate of same Delivered event
        var ingestedDup = await webhook.IngestAsync("{}", new BrevoWebhookPayload("delivered", "user@gmail.com", "<msg-wh-1>", t2, null, null, null));
        // Older Request event arrives out of order
        var ingestedOlder = await webhook.IngestAsync("{}", new BrevoWebhookPayload("request", "user@gmail.com", "<msg-wh-1>", t1, null, null, null));

        Assert.True(ingested1);
        Assert.False(ingestedDup);
        Assert.True(ingestedOlder);

        await webhook.ProcessPendingEventsAsync();

        var updated = await db.EmailRequests.SingleAsync();
        Assert.Equal(EmailStatus.Delivered, updated.Status);
    }

    [Fact]
    public async Task ReconciliationService_StuckSendingRecoveredAndResendRequiresAcknowledgement()
    {
        await using var db = CreateDb(nameof(ReconciliationService_StuckSendingRecoveredAndResendRequiresAcknowledgement));
        var req = new EmailRequest
        {
            EmailRequestId = "req-rec-1",
            EventId = "evt-rec-1",
            SourceService = "TicketService",
            TemplateCode = "TICKET_CREATED",
            RecipientEmail = "user@gmail.com",
            Status = EmailStatus.Processing,
            CorrelationId = "corr-rec-1"
        };
        db.EmailRequests.Add(req);
        db.EmailProviderAttempts.Add(new EmailProviderAttempt
        {
            AttemptId = "att-stuck-1",
            EmailRequest = req,
            ProviderName = "Brevo",
            Status = AttemptStatus.Sending,
            CorrelationId = "corr-rec-1",
            StartedAtUtc = DateTime.UtcNow.AddMinutes(-10)
        });
        await db.SaveChangesAsync();

        var quota = new ProviderQuotaMonitor(db, Options.Create(new QuotaOptions()), NullLogger<ProviderQuotaMonitor>.Instance);
        var reconciliation = new UnknownReconciliationService(
            db,
            new MockEmailProvider(NullLogger<MockEmailProvider>.Instance),
            quota,
            NullLogger<UnknownReconciliationService>.Instance);

        var recovered = await reconciliation.RecoverStuckSendingAttemptsAsync(TimeSpan.FromMinutes(2));
        Assert.Equal(1, recovered);
        Assert.Equal(EmailStatus.Unknown, req.Status);

        await Assert.ThrowsAsync<AppValidationException>(() =>
            reconciliation.ControlledResendAsync(req.Id, new ManualResendRequest(false, "Try again"), "Admin"));

        var resend = await reconciliation.ControlledResendAsync(req.Id, new ManualResendRequest(true, "Verified not delivered"), "Admin");
        Assert.True(resend.Succeeded);
        Assert.Equal("Submitted", resend.NewStatus);
        Assert.Equal(1, req.RetryCount);
    }

    private sealed class FlakyEmailProvider : IEmailProvider
    {
        private int _calls;
        public string ProviderName => "Brevo";

        public Task<EmailSendResult> SendAsync(EmailSendRequest request, CancellationToken cancellationToken = default)
        {
            _calls++;
            if (_calls <= 2)
            {
                return Task.FromResult(new EmailSendResult(ProviderOutcomeType.TransientFailure, ProviderName, HttpStatusCode: 503, ErrorMessage: "503 Service Unavailable"));
            }
            return Task.FromResult(new EmailSendResult(ProviderOutcomeType.Succeeded, ProviderName, ProviderMessageId: "<ok-after-retry>", HttpStatusCode: 201));
        }
    }

    [Fact]
    public async Task IdempotentHandler_Transient503ThenSuccess_PersistsPollyRetryCount()
    {
        await using var db = CreateDb(nameof(IdempotentHandler_Transient503ThenSuccess_PersistsPollyRetryCount));
        await DefaultTemplateSeeder.SeedDefaultsAsync(db);

        var handler = new IdempotentEmailEventHandler(
            db,
            new ScribanTemplateEngine(),
            new FlakyEmailProvider(),
            new ProviderQuotaMonitor(db, Options.Create(new QuotaOptions()), NullLogger<ProviderQuotaMonitor>.Instance),
            NullLogger<IdempotentEmailEventHandler>.Instance);

        var @event = new EmailRequestedEvent
        {
            EventId = "evt-retry-1",
            EmailRequestId = "req-retry-1",
            SourceService = "TicketService",
            TemplateCode = TemplateCodes.TicketCreated,
            RecipientEmail = "user@gmail.com",
            DynamicData = new Dictionary<string, object?> { ["ticketId"] = "T-1", ["title"] = "Test", ["priority"] = "High" },
            CorrelationId = "corr-retry-1"
        };

        var result = await handler.HandleAsync(@event, @event.EventId, 1);

        Assert.Equal(MessageDisposition.Complete, result.Disposition);
        var saved = await db.EmailRequests.SingleAsync();
        Assert.Equal(EmailStatus.Submitted, saved.Status);
        Assert.Equal(2, saved.RetryCount);
    }
}
