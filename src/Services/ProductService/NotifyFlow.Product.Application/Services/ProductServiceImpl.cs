using FluentValidation;
using NotifyFlow.Common.Exceptions;
using NotifyFlow.Messaging.Contracts.Constants;
using NotifyFlow.Messaging.Contracts.Events;
using NotifyFlow.Product.Application.DTOs;
using NotifyFlow.Product.Domain.Interfaces;

namespace NotifyFlow.Product.Application.Services;

public interface IProductService
{
    Task<ProductDto> CreateAsync(CreateProductRequest request, string correlationId, CancellationToken cancellationToken = default);
    Task<ProductDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ProductDto> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken cancellationToken = default);
}

public interface IProductEventPublisher
{
    Task PublishAsync(EmailRequestedEvent @event, CancellationToken cancellationToken = default);
}

public sealed class ProductServiceImpl : IProductService
{
    private readonly IProductRepository _repository;
    private readonly IProductEventPublisher _eventPublisher;
    private readonly IValidator<CreateProductRequest> _createValidator;
    private readonly IValidator<UpdateProductRequest> _updateValidator;

    public ProductServiceImpl(
        IProductRepository repository,
        IProductEventPublisher eventPublisher,
        IValidator<CreateProductRequest> createValidator,
        IValidator<UpdateProductRequest> updateValidator)
    {
        _repository = repository;
        _eventPublisher = eventPublisher;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<ProductDto> CreateAsync(CreateProductRequest request, string correlationId, CancellationToken cancellationToken = default)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new AppValidationException(validation.ToDictionary());
        }

        var product = Domain.Entities.Product.Create(request.Name, request.Sku, request.Price, request.OwnerEmail);
        await _repository.AddAsync(product, cancellationToken);

        var @event = new EmailRequestedEvent
        {
            EventId = Guid.NewGuid().ToString("N"),
            EmailRequestId = Guid.NewGuid().ToString("N"),
            SourceService = "ProductService",
            TemplateCode = TemplateCodes.ProductCreated,
            RecipientEmail = product.OwnerEmail,
            DynamicData = new Dictionary<string, object?>
            {
                ["productName"] = product.Name,
                ["sku"] = product.Sku,
                ["price"] = product.Price
            },
            CreatedAtUtc = DateTime.UtcNow,
            CorrelationId = correlationId
        };

        await _eventPublisher.PublishAsync(@event, cancellationToken);

        return MapToDto(product);
    }

    public async Task<ProductDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var product = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Product", id);

        return MapToDto(product);
    }

    public async Task<IReadOnlyList<ProductDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var products = await _repository.GetAllAsync(cancellationToken);
        return products.Select(MapToDto).ToList();
    }

    public async Task<ProductDto> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new AppValidationException(validation.ToDictionary());
        }

        var product = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Product", id);

        product.Update(request.Name, request.Price, request.IsActive);
        await _repository.UpdateAsync(product, cancellationToken);

        return MapToDto(product);
    }

    private static ProductDto MapToDto(Domain.Entities.Product p) =>
        new(p.Id, p.Name, p.Sku, p.Price, p.OwnerEmail, p.IsActive, p.CreatedAtUtc, p.UpdatedAtUtc);
}
