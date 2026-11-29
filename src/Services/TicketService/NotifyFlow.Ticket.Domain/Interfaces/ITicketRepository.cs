namespace NotifyFlow.Ticket.Domain.Interfaces;

public interface ITicketRepository
{
    Task<Entities.Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Entities.Ticket>> GetAllAsync(CancellationToken cancellationToken = default);
    Task AddAsync(Entities.Ticket ticket, CancellationToken cancellationToken = default);
    Task UpdateAsync(Entities.Ticket ticket, CancellationToken cancellationToken = default);
}
