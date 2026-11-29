using NotifyFlow.Employee.Domain.Entities;

namespace NotifyFlow.Employee.Domain.Interfaces;

public interface IEmployeeRepository
{
    Task<Entities.Employee?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Entities.Employee>> GetAllAsync(CancellationToken cancellationToken = default);
    Task AddAsync(Entities.Employee employee, CancellationToken cancellationToken = default);
    Task UpdateAsync(Entities.Employee employee, CancellationToken cancellationToken = default);
}
