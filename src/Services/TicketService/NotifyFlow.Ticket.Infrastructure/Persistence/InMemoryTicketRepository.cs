using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using NotifyFlow.Messaging.Contracts.Events;
using NotifyFlow.Ticket.Application.Services;
using NotifyFlow.Ticket.Domain.Interfaces;

namespace NotifyFlow.Ticket.Infrastructure.Persistence;

public sealed class InMemoryTicketRepository : ITicketRepository
{
    private readonly ConcurrentDictionary<Guid, Domain.Entities.Ticket> _store = new();

    public Task<Domain.Entities.Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(_store.TryGetValue(id, out var ticket) ? ticket : null);

    public Task<IReadOnlyList<Domain.Entities.Ticket>> GetAllAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Domain.Entities.Ticket>>(_store.Values.OrderByDescending(t => t.CreatedAtUtc).ToList());

    public Task AddAsync(Domain.Entities.Ticket ticket, CancellationToken cancellationToken = default)
    {
        _store[ticket.Id] = ticket;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Domain.Entities.Ticket ticket, CancellationToken cancellationToken = default)
    {
        _store[ticket.Id] = ticket;
        return Task.CompletedTask;
    }
}

public sealed class LoggingTicketEventPublisher : ITicketEventPublisher
{
    private readonly ILogger<LoggingTicketEventPublisher> _logger;

    public LoggingTicketEventPublisher(ILogger<LoggingTicketEventPublisher> logger)
    {
        _logger = logger;
    }

    public Task PublishAsync(EmailRequestedEvent @event, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Phase 1 event staged: EventId={EventId}, TemplateCode={TemplateCode}, Recipient={RecipientEmail}, CorrelationId={CorrelationId}",
            @event.EventId, @event.TemplateCode, @event.RecipientEmail, @event.CorrelationId);
        return Task.CompletedTask;
    }
}
