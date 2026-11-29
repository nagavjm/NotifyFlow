using FluentValidation;
using NotifyFlow.Common.Exceptions;
using NotifyFlow.Employee.Application.DTOs;
using NotifyFlow.Employee.Domain.Interfaces;
using NotifyFlow.Messaging.Contracts.Constants;
using NotifyFlow.Messaging.Contracts.Events;

namespace NotifyFlow.Employee.Application.Services;

public interface IEmployeeService
{
    Task<EmployeeDto> CreateAsync(CreateEmployeeRequest request, string correlationId, CancellationToken cancellationToken = default);
    Task<EmployeeDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EmployeeDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<EmployeeDto> UpdateAsync(Guid id, UpdateEmployeeRequest request, CancellationToken cancellationToken = default);
}

public interface IEmployeeEventPublisher
{
    Task PublishAsync(EmailRequestedEvent @event, CancellationToken cancellationToken = default);
}

public sealed class EmployeeServiceImpl : IEmployeeService
{
    private readonly IEmployeeRepository _repository;
    private readonly IEmployeeEventPublisher _eventPublisher;
    private readonly IValidator<CreateEmployeeRequest> _createValidator;
    private readonly IValidator<UpdateEmployeeRequest> _updateValidator;

    public EmployeeServiceImpl(
        IEmployeeRepository repository,
        IEmployeeEventPublisher eventPublisher,
        IValidator<CreateEmployeeRequest> createValidator,
        IValidator<UpdateEmployeeRequest> updateValidator)
    {
        _repository = repository;
        _eventPublisher = eventPublisher;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<EmployeeDto> CreateAsync(CreateEmployeeRequest request, string correlationId, CancellationToken cancellationToken = default)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new AppValidationException(validation.ToDictionary());
        }

        var employee = Domain.Entities.Employee.Create(request.FullName, request.Email, request.Department);
        await _repository.AddAsync(employee, cancellationToken);

        var @event = new EmailRequestedEvent
        {
            EventId = Guid.NewGuid().ToString("N"),
            EmailRequestId = Guid.NewGuid().ToString("N"),
            SourceService = "EmployeeService",
            TemplateCode = TemplateCodes.EmployeeWelcome,
            RecipientEmail = employee.Email,
            DynamicData = new Dictionary<string, object?>
            {
                ["userName"] = employee.FullName,
                ["department"] = employee.Department
            },
            CreatedAtUtc = DateTime.UtcNow,
            CorrelationId = correlationId
        };

        await _eventPublisher.PublishAsync(@event, cancellationToken);

        return MapToDto(employee);
    }

    public async Task<EmployeeDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var employee = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Employee", id);

        return MapToDto(employee);
    }

    public async Task<IReadOnlyList<EmployeeDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var employees = await _repository.GetAllAsync(cancellationToken);
        return employees.Select(MapToDto).ToList();
    }

    public async Task<EmployeeDto> UpdateAsync(Guid id, UpdateEmployeeRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new AppValidationException(validation.ToDictionary());
        }

        var employee = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Employee", id);

        employee.Update(request.FullName, request.Department, request.IsActive);
        await _repository.UpdateAsync(employee, cancellationToken);

        return MapToDto(employee);
    }

    private static EmployeeDto MapToDto(Domain.Entities.Employee e) =>
        new(e.Id, e.FullName, e.Email, e.Department, e.IsActive, e.CreatedAtUtc, e.UpdatedAtUtc);
}
