using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Infrastructure.Messaging;
using NotifyFlow.Email.Infrastructure.Persistence;
using NotifyFlow.Messaging.Contracts.Constants;
using NotifyFlow.Messaging.Contracts.Events;

namespace NotifyFlow.UnitTests;

public sealed class ServiceBusConsumerTests
{
    private static EmailDbContext CreateInMemoryEmailDb(string name)
    {
        var options = new DbContextOptionsBuilder<EmailDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new EmailDbContext(options);
    }

    [Fact]
    public async Task HandleAsync_ValidEvent_PersistsEmailRequestAndProcessedMessage()
    {
        await using var db = CreateInMemoryEmailDb(nameof(HandleAsync_ValidEvent_PersistsEmailRequestAndProcessedMessage));
        var handler = new IdempotentEmailEventHandler(db, NullLogger<IdempotentEmailEventHandler>.Instance);

        var @event = new EmailRequestedEvent
        {
            EventId = "evt-1001",
            EmailRequestId = "req-2001",
            SourceService = "EmployeeService",
            TemplateCode = TemplateCodes.EmployeeWelcome,
            RecipientEmail = "user@gmail.com",
            CorrelationId = "corr-3001"
        };

        var result = await handler.HandleAsync(@event, @event.EventId, 1);

        Assert.Equal(MessageDisposition.Complete, result.Disposition);
        Assert.Single(db.EmailRequests);
        Assert.Single(db.ProcessedMessages);
    }

    [Fact]
    public async Task HandleAsync_DuplicateMessageDelivery_CompletesWithoutDuplicatingEmailRequest()
    {
        await using var db = CreateInMemoryEmailDb(nameof(HandleAsync_DuplicateMessageDelivery_CompletesWithoutDuplicatingEmailRequest));
        var handler = new IdempotentEmailEventHandler(db, NullLogger<IdempotentEmailEventHandler>.Instance);

        var @event = new EmailRequestedEvent
        {
            EventId = "evt-dup-1",
            EmailRequestId = "req-dup-1",
            SourceService = "ProductService",
            TemplateCode = TemplateCodes.ProductCreated,
            RecipientEmail = "owner@notifyflow.local",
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
        await using var db = CreateInMemoryEmailDb(nameof(HandleAsync_InvalidEventPayload_ReturnsDeadLetter));
        var handler = new IdempotentEmailEventHandler(db, NullLogger<IdempotentEmailEventHandler>.Instance);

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
