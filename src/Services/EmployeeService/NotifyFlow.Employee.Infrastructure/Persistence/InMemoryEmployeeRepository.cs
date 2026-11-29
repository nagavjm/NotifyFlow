using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using NotifyFlow.Employee.Application.Services;
using NotifyFlow.Employee.Domain.Interfaces;
using NotifyFlow.Messaging.Contracts.Events;

namespace NotifyFlow.Employee.Infrastructure.Persistence;

public sealed class InMemoryEmployeeRepository : IEmployeeRepository
{
    private readonly ConcurrentDictionary<Guid, Domain.Entities.Employee> _store = new();

    public Task<Domain.Entities.Employee?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(_store.TryGetValue(id, out var employee) ? employee : null);

    public Task<IReadOnlyList<Domain.Entities.Employee>> GetAllAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Domain.Entities.Employee>>(_store.Values.OrderByDescending(e => e.CreatedAtUtc).ToList());

    public Task AddAsync(Domain.Entities.Employee employee, CancellationToken cancellationToken = default)
    {
        _store[employee.Id] = employee;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Domain.Entities.Employee employee, CancellationToken cancellationToken = default)
    {
        _store[employee.Id] = employee;
        return Task.CompletedTask;
    }
}

public sealed class LoggingEmployeeEventPublisher : IEmployeeEventPublisher
{
    private readonly ILogger<LoggingEmployeeEventPublisher> _logger;

    public LoggingEmployeeEventPublisher(ILogger<LoggingEmployeeEventPublisher> logger)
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
