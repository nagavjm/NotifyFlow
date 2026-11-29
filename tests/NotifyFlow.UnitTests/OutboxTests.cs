using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NotifyFlow.Common.Outbox;
using NotifyFlow.Employee.Application.DTOs;
using NotifyFlow.Employee.Application.Services;
using NotifyFlow.Employee.Application.Validators;
using NotifyFlow.Employee.Infrastructure.Persistence;

namespace NotifyFlow.UnitTests;

public sealed class OutboxTests
{
    private sealed class RecordingTransport : ITopicMessageTransport
    {
        public List<OutboxMessage> Published { get; } = [];
        public bool ShouldFail { get; set; }

        public Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
            {
                throw new InvalidOperationException("Simulated Service Bus outage");
            }
            Published.Add(message);
            return Task.CompletedTask;
        }
    }

    private static EmployeeDbContext CreateInMemoryDb(string name)
    {
        var options = new DbContextOptionsBuilder<EmployeeDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new EmployeeDbContext(options);
    }

    [Fact]
    public async Task CreateEmployee_SavesEntityAndOutboxMessageAtomically_AndOutboxProcessorPublishes()
    {
        await using var db = CreateInMemoryDb(nameof(CreateEmployee_SavesEntityAndOutboxMessageAtomically_AndOutboxProcessorPublishes));
        var repo = new EfEmployeeRepository(db);
        var publisher = new OutboxEmployeeEventPublisher(db);
        var service = new EmployeeServiceImpl(repo, publisher, new CreateEmployeeRequestValidator(), new UpdateEmployeeRequestValidator());

        var created = await service.CreateAsync(new CreateEmployeeRequest("Nagarajan", "user@gmail.com", "Platform"), "corr-99");

        Assert.Single(db.Employees);
        var outbox = await db.OutboxMessages.SingleAsync();
        Assert.Equal(OutboxStatus.Pending, outbox.Status);
        Assert.Equal("corr-99", outbox.CorrelationId);
        Assert.Null(outbox.PublishedAtUtc);

        var transport = new RecordingTransport();
        var processor = new OutboxProcessor<EmployeeDbContext>(db, transport, NullLogger<OutboxProcessor<EmployeeDbContext>>.Instance);
        var count = await processor.ProcessBatchAsync(new OutboxOptions());

        Assert.Equal(1, count);
        Assert.Single(transport.Published);
        var updated = await db.OutboxMessages.SingleAsync();
        Assert.Equal(OutboxStatus.Published, updated.Status);
        Assert.NotNull(updated.PublishedAtUtc);
    }

    [Fact]
    public async Task OutboxProcessor_WhenTransportFails_DoesNotMarkPublishedAndSchedulesRetry()
    {
        await using var db = CreateInMemoryDb(nameof(OutboxProcessor_WhenTransportFails_DoesNotMarkPublishedAndSchedulesRetry));
        db.OutboxMessages.Add(new OutboxMessage
        {
            EventId = "evt-fail-1",
            EventType = "EmailRequestedEvent",
            Payload = "{}",
            CorrelationId = "corr-1",
            Status = OutboxStatus.Pending
        });
        await db.SaveChangesAsync();

        var transport = new RecordingTransport { ShouldFail = true };
        var processor = new OutboxProcessor<EmployeeDbContext>(db, transport, NullLogger<OutboxProcessor<EmployeeDbContext>>.Instance);
        await processor.ProcessBatchAsync(new OutboxOptions());

        var msg = await db.OutboxMessages.SingleAsync();
        Assert.Equal(OutboxStatus.Pending, msg.Status);
        Assert.Null(msg.PublishedAtUtc);
        Assert.Equal(1, msg.RetryCount);
        Assert.NotNull(msg.NextAttemptAtUtc);
        Assert.Contains("Simulated Service Bus outage", msg.LastError);
    }

    [Fact]
    public async Task OutboxProcessor_ExpiredLease_RecoversAndPublishesMessage()
    {
        await using var db = CreateInMemoryDb(nameof(OutboxProcessor_ExpiredLease_RecoversAndPublishesMessage));
        db.OutboxMessages.Add(new OutboxMessage
        {
            EventId = "evt-crash-1",
            EventType = "EmailRequestedEvent",
            Payload = "{}",
            CorrelationId = "corr-2",
            Status = OutboxStatus.Processing,
            LeaseOwner = "dead-worker-1",
            LeaseExpiresAtUtc = DateTime.UtcNow.AddMinutes(-5)
        });
        await db.SaveChangesAsync();

        var transport = new RecordingTransport();
        var processor = new OutboxProcessor<EmployeeDbContext>(db, transport, NullLogger<OutboxProcessor<EmployeeDbContext>>.Instance);
        var count = await processor.ProcessBatchAsync(new OutboxOptions());

        Assert.Equal(1, count);
        Assert.Single(transport.Published);
        var msg = await db.OutboxMessages.SingleAsync();
        Assert.Equal(OutboxStatus.Published, msg.Status);
    }
}
