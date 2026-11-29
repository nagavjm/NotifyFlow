namespace NotifyFlow.Product.Application.DTOs;

public sealed record ProductDto(
    Guid Id,
    string Name,
    string Sku,
    decimal Price,
    string OwnerEmail,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record CreateProductRequest(
    string Name,
    string Sku,
    decimal Price,
    string OwnerEmail);

public sealed record UpdateProductRequest(
    string Name,
    decimal Price,
    bool IsActive);
