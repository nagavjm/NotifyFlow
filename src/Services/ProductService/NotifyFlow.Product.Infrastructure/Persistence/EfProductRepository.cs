using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NotifyFlow.Common.Outbox;
using NotifyFlow.Messaging.Contracts.Events;
using NotifyFlow.Product.Application.Services;
using NotifyFlow.Product.Domain.Interfaces;

namespace NotifyFlow.Product.Infrastructure.Persistence;

public sealed class EfProductRepository : IProductRepository
{
    private readonly ProductDbContext _dbContext;

    public EfProductRepository(ProductDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Domain.Entities.Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => await _dbContext.Products.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Domain.Entities.Product>> GetAllAsync(CancellationToken cancellationToken = default)
        => await _dbContext.Products.OrderByDescending(p => p.CreatedAtUtc).ToListAsync(cancellationToken);

    public Task AddAsync(Domain.Entities.Product product, CancellationToken cancellationToken = default)
    {
        _dbContext.Products.Add(product);
        return Task.CompletedTask;
    }

    public async Task UpdateAsync(Domain.Entities.Product product, CancellationToken cancellationToken = default)
    {
        _dbContext.Products.Update(product);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed class OutboxProductEventPublisher : IProductEventPublisher
{
    private readonly ProductDbContext _dbContext;

    public OutboxProductEventPublisher(ProductDbContext dbContext)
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
        // Saves Product + OutboxMessage in the same database transaction
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
