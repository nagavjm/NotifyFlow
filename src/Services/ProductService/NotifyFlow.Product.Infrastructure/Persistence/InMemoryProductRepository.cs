using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using NotifyFlow.Messaging.Contracts.Events;
using NotifyFlow.Product.Application.Services;
using NotifyFlow.Product.Domain.Interfaces;

namespace NotifyFlow.Product.Infrastructure.Persistence;

public sealed class InMemoryProductRepository : IProductRepository
{
    private readonly ConcurrentDictionary<Guid, Domain.Entities.Product> _store = new();

    public Task<Domain.Entities.Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(_store.TryGetValue(id, out var product) ? product : null);

    public Task<IReadOnlyList<Domain.Entities.Product>> GetAllAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Domain.Entities.Product>>(_store.Values.OrderByDescending(p => p.CreatedAtUtc).ToList());

    public Task AddAsync(Domain.Entities.Product product, CancellationToken cancellationToken = default)
    {
        _store[product.Id] = product;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Domain.Entities.Product product, CancellationToken cancellationToken = default)
    {
        _store[product.Id] = product;
        return Task.CompletedTask;
    }
}

public sealed class LoggingProductEventPublisher : IProductEventPublisher
{
    private readonly ILogger<LoggingProductEventPublisher> _logger;

    public LoggingProductEventPublisher(ILogger<LoggingProductEventPublisher> logger)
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
