using FluentValidation;
using NotifyFlow.Common.Exceptions;
using NotifyFlow.Messaging.Contracts.Constants;
using NotifyFlow.Messaging.Contracts.Events;
using NotifyFlow.Ticket.Application.DTOs;
using NotifyFlow.Ticket.Domain.Interfaces;

namespace NotifyFlow.Ticket.Application.Services;

public interface ITicketService
{
    Task<TicketDto> CreateAsync(CreateTicketRequest request, string correlationId, CancellationToken cancellationToken = default);
    Task<TicketDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<TicketDto> UpdateAsync(Guid id, UpdateTicketRequest request, CancellationToken cancellationToken = default);
}

public interface ITicketEventPublisher
{
    Task PublishAsync(EmailRequestedEvent @event, CancellationToken cancellationToken = default);
}

public sealed class TicketServiceImpl : ITicketService
{
    private readonly ITicketRepository _repository;
    private readonly ITicketEventPublisher _eventPublisher;
    private readonly IValidator<CreateTicketRequest> _createValidator;
    private readonly IValidator<UpdateTicketRequest> _updateValidator;

    public TicketServiceImpl(
        ITicketRepository repository,
        ITicketEventPublisher eventPublisher,
        IValidator<CreateTicketRequest> createValidator,
        IValidator<UpdateTicketRequest> updateValidator)
    {
        _repository = repository;
        _eventPublisher = eventPublisher;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<TicketDto> CreateAsync(CreateTicketRequest request, string correlationId, CancellationToken cancellationToken = default)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new AppValidationException(validation.ToDictionary());
        }

        var ticket = Domain.Entities.Ticket.Create(request.Title, request.Description, request.Priority, request.RequesterEmail);
        await _repository.AddAsync(ticket, cancellationToken);

        var @event = new EmailRequestedEvent
        {
            EventId = Guid.NewGuid().ToString("N"),
            EmailRequestId = Guid.NewGuid().ToString("N"),
            SourceService = "TicketService",
            TemplateCode = TemplateCodes.TicketCreated,
            RecipientEmail = ticket.RequesterEmail,
            DynamicData = new Dictionary<string, object?>
            {
                ["ticketId"] = ticket.Id,
                ["title"] = ticket.Title,
                ["priority"] = ticket.Priority
            },
            CreatedAtUtc = DateTime.UtcNow,
            CorrelationId = correlationId
        };

        await _eventPublisher.PublishAsync(@event, cancellationToken);

        return MapToDto(ticket);
    }

    public async Task<TicketDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var ticket = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Ticket", id);

        return MapToDto(ticket);
    }

    public async Task<IReadOnlyList<TicketDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var tickets = await _repository.GetAllAsync(cancellationToken);
        return tickets.Select(MapToDto).ToList();
    }

    public async Task<TicketDto> UpdateAsync(Guid id, UpdateTicketRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new AppValidationException(validation.ToDictionary());
        }

        var ticket = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Ticket", id);

        ticket.Update(request.Title, request.Description, request.Priority, request.Status);
        await _repository.UpdateAsync(ticket, cancellationToken);

        return MapToDto(ticket);
    }

    private static TicketDto MapToDto(Domain.Entities.Ticket t) =>
        new(t.Id, t.Title, t.Description, t.Priority, t.Status, t.RequesterEmail, t.CreatedAtUtc, t.UpdatedAtUtc);
}
