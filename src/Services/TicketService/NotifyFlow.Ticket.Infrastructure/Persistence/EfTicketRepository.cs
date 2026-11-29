using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NotifyFlow.Common.Outbox;
using NotifyFlow.Messaging.Contracts.Events;
using NotifyFlow.Ticket.Application.Services;
using NotifyFlow.Ticket.Domain.Interfaces;

namespace NotifyFlow.Ticket.Infrastructure.Persistence;

public sealed class EfTicketRepository : ITicketRepository
{
    private readonly TicketDbContext _dbContext;

    public EfTicketRepository(TicketDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Domain.Entities.Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => await _dbContext.Tickets.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Domain.Entities.Ticket>> GetAllAsync(CancellationToken cancellationToken = default)
        => await _dbContext.Tickets.OrderByDescending(t => t.CreatedAtUtc).ToListAsync(cancellationToken);

    public Task AddAsync(Domain.Entities.Ticket ticket, CancellationToken cancellationToken = default)
    {
        _dbContext.Tickets.Add(ticket);
        return Task.CompletedTask;
    }

    public async Task UpdateAsync(Domain.Entities.Ticket ticket, CancellationToken cancellationToken = default)
    {
        _dbContext.Tickets.Update(ticket);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed class OutboxTicketEventPublisher : ITicketEventPublisher
{
    private readonly TicketDbContext _dbContext;

    public OutboxTicketEventPublisher(TicketDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task PublishAsync(EmailRequestedEvent @event, CancellationToken cancellationToken = default)
    {
        var outboxMessage = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = @event.EventId,
            EventType = nameof(EmailRequestedEvent),
            Payload = JsonSerializer.Serialize(@event),
            CorrelationId = @event.CorrelationId,
            CreatedAtUtc = @event.CreatedAtUtc,
            Status = OutboxStatus.Pending
        };

        _dbContext.OutboxMessages.Add(outboxMessage);
        // Saves Ticket + OutboxMessage in the same database transaction
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
