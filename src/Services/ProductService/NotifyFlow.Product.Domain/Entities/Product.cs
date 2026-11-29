namespace NotifyFlow.Product.Domain.Entities;

public sealed class Product
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Sku { get; private set; } = string.Empty;
    public decimal Price { get; private set; }
    public string OwnerEmail { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private Product() { }

    public static Product Create(string name, string sku, decimal price, string ownerEmail)
    {
        return new Product
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Sku = sku.Trim().ToUpperInvariant(),
            Price = price,
            OwnerEmail = ownerEmail.Trim().ToLowerInvariant(),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    public void Update(string name, decimal price, bool isActive)
    {
        Name = name.Trim();
        Price = price;
        IsActive = isActive;
        UpdatedAtUtc = DateTime.UtcNow;
    }
}
