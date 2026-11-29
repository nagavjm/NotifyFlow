using NotifyFlow.Messaging.Contracts.Constants;
using NotifyFlow.Messaging.Contracts.Events;
using NotifyFlow.Ticket.Application.DTOs;
using NotifyFlow.Ticket.Application.Services;
using NotifyFlow.Ticket.Application.Validators;
using NotifyFlow.Ticket.Infrastructure.Persistence;

namespace NotifyFlow.UnitTests;

public sealed class TicketServiceTests
{
    private sealed class CapturingPublisher : ITicketEventPublisher
    {
        public List<EmailRequestedEvent> Published { get; } = [];
        public Task PublishAsync(EmailRequestedEvent @event, CancellationToken cancellationToken = default)
        {
            Published.Add(@event);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task CreateAsync_ValidRequest_SavesTicketAndPublishesCreatedEvent()
    {
        var repo = new InMemoryTicketRepository();
        var publisher = new CapturingPublisher();
        var service = new TicketServiceImpl(
            repo,
            publisher,
            new CreateTicketRequestValidator(),
            new UpdateTicketRequestValidator());

        var result = await service.CreateAsync(
            new CreateTicketRequest("SMTP latency", "Investigate timeout", "High", "requester@notifyflow.local"),
            "corr-3001");

        Assert.Equal("Open", result.Status);
        Assert.Single(publisher.Published);
        Assert.Equal(TemplateCodes.TicketCreated, publisher.Published[0].TemplateCode);
        Assert.Equal("TicketService", publisher.Published[0].SourceService);
    }
}
