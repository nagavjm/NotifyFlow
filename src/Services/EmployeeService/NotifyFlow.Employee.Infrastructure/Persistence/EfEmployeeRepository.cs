using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NotifyFlow.Common.Outbox;
using NotifyFlow.Employee.Application.Services;
using NotifyFlow.Employee.Domain.Interfaces;
using NotifyFlow.Messaging.Contracts.Events;

namespace NotifyFlow.Employee.Infrastructure.Persistence;

public sealed class EfEmployeeRepository : IEmployeeRepository
{
    private readonly EmployeeDbContext _dbContext;

    public EfEmployeeRepository(EmployeeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Domain.Entities.Employee?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => await _dbContext.Employees.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Domain.Entities.Employee>> GetAllAsync(CancellationToken cancellationToken = default)
        => await _dbContext.Employees.OrderByDescending(e => e.CreatedAtUtc).ToListAsync(cancellationToken);

    public Task AddAsync(Domain.Entities.Employee employee, CancellationToken cancellationToken = default)
    {
        _dbContext.Employees.Add(employee);
        return Task.CompletedTask;
    }

    public async Task UpdateAsync(Domain.Entities.Employee employee, CancellationToken cancellationToken = default)
    {
        _dbContext.Employees.Update(employee);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed class OutboxEmployeeEventPublisher : IEmployeeEventPublisher
{
    private readonly EmployeeDbContext _dbContext;

    public OutboxEmployeeEventPublisher(EmployeeDbContext dbContext)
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
        // Saves Employee + OutboxMessage in the same database transaction
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
