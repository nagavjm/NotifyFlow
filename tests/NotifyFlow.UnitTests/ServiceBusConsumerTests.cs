using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Domain.Enums;
using NotifyFlow.Email.Infrastructure.Messaging;
using NotifyFlow.Email.Infrastructure.Persistence;
using NotifyFlow.Email.Infrastructure.Providers;
using NotifyFlow.Email.Infrastructure.Templates;
using NotifyFlow.Messaging.Contracts.Constants;
using NotifyFlow.Messaging.Contracts.Events;

namespace NotifyFlow.UnitTests;

public sealed class ServiceBusConsumerTests
{
    private static async Task<EmailDbContext> CreateSeededEmailDbAsync(string name)
    {
        var options = new DbContextOptionsBuilder<EmailDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        var db = new EmailDbContext(options);
        await DefaultTemplateSeeder.SeedDefaultsAsync(db);
        return db;
    }

    [Fact]
    public async Task HandleAsync_ValidEvent_RendersSendsAndMarksSubmitted()
    {
        await using var db = await CreateSeededEmailDbAsync(nameof(HandleAsync_ValidEvent_RendersSendsAndMarksSubmitted));
        var handler = new IdempotentEmailEventHandler(
            db,
            new ScribanTemplateEngine(),
            new MockEmailProvider(NullLogger<MockEmailProvider>.Instance),
            NullLogger<IdempotentEmailEventHandler>.Instance);

        var @event = new EmailRequestedEvent
        {
            EventId = "evt-1001",
            EmailRequestId = "req-2001",
            SourceService = "EmployeeService",
            TemplateCode = TemplateCodes.EmployeeWelcome,
            RecipientEmail = "user@gmail.com",
            DynamicData = new Dictionary<string, object?> { ["userName"] = "Nagarajan", ["department"] = "Cloud" },
            CorrelationId = "corr-3001"
        };

        var result = await handler.HandleAsync(@event, @event.EventId, 1);

        Assert.Equal(MessageDisposition.Complete, result.Disposition);
        var req = await db.EmailRequests.SingleAsync();
        Assert.Equal(EmailStatus.Submitted, req.Status);
        Assert.Contains("Nagarajan", req.RenderedHtml);
        Assert.NotNull(req.ProviderMessageId);
        Assert.Single(db.ProcessedMessages);
        Assert.Single(db.EmailProviderAttempts);
    }

    [Fact]
    public async Task HandleAsync_DuplicateMessageDelivery_CompletesWithoutDuplicatingEmailRequest()
    {
        await using var db = await CreateSeededEmailDbAsync(nameof(HandleAsync_DuplicateMessageDelivery_CompletesWithoutDuplicatingEmailRequest));
        var handler = new IdempotentEmailEventHandler(
            db,
            new ScribanTemplateEngine(),
            new MockEmailProvider(NullLogger<MockEmailProvider>.Instance),
            NullLogger<IdempotentEmailEventHandler>.Instance);

        var @event = new EmailRequestedEvent
        {
            EventId = "evt-dup-1",
            EmailRequestId = "req-dup-1",
            SourceService = "ProductService",
            TemplateCode = TemplateCodes.ProductCreated,
            RecipientEmail = "owner@notifyflow.local",
            DynamicData = new Dictionary<string, object?> { ["productName"] = "Sensor", ["sku"] = "S1", ["price"] = 10 },
            CorrelationId = "corr-dup"
        };

        var first = await handler.HandleAsync(@event, @event.EventId, 1);
        var second = await handler.HandleAsync(@event, @event.EventId, 2);

        Assert.Equal(MessageDisposition.Complete, first.Disposition);
        Assert.Equal(MessageDisposition.Complete, second.Disposition);
        Assert.Equal("DuplicateSkipped", second.Reason);
        Assert.Single(db.EmailRequests);
        Assert.Single(db.ProcessedMessages);
    }

    [Fact]
    public async Task HandleAsync_InvalidEventPayload_ReturnsDeadLetter()
    {
        await using var db = await CreateSeededEmailDbAsync(nameof(HandleAsync_InvalidEventPayload_ReturnsDeadLetter));
        var handler = new IdempotentEmailEventHandler(
            db,
            new ScribanTemplateEngine(),
            new MockEmailProvider(NullLogger<MockEmailProvider>.Instance),
            NullLogger<IdempotentEmailEventHandler>.Instance);

        var invalid = new EmailRequestedEvent
        {
            EventId = "evt-bad-1",
            EmailRequestId = "req-bad-1",
            SourceService = "TicketService",
            TemplateCode = "",
            RecipientEmail = "",
            CorrelationId = "corr-bad"
        };

        var result = await handler.HandleAsync(invalid, invalid.EventId, 1);

        Assert.Equal(MessageDisposition.DeadLetter, result.Disposition);
        Assert.Equal("InvalidEventPayload", result.Reason);
        Assert.Empty(db.EmailRequests);
    }
}
