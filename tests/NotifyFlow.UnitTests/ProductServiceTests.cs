using NotifyFlow.Messaging.Contracts.Constants;
using NotifyFlow.Messaging.Contracts.Events;
using NotifyFlow.Product.Application.DTOs;
using NotifyFlow.Product.Application.Services;
using NotifyFlow.Product.Application.Validators;
using NotifyFlow.Product.Infrastructure.Persistence;

namespace NotifyFlow.UnitTests;

public sealed class ProductServiceTests
{
    private sealed class CapturingPublisher : IProductEventPublisher
    {
        public List<EmailRequestedEvent> Published { get; } = [];
        public Task PublishAsync(EmailRequestedEvent @event, CancellationToken cancellationToken = default)
        {
            Published.Add(@event);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task CreateAsync_ValidRequest_SavesProductAndPublishesCreatedEvent()
    {
        var repo = new InMemoryProductRepository();
        var publisher = new CapturingPublisher();
        var service = new ProductServiceImpl(
            repo,
            publisher,
            new CreateProductRequestValidator(),
            new UpdateProductRequestValidator());

        var result = await service.CreateAsync(
            new CreateProductRequest("Cloud Sensor", "SKU-100", 49.99m, "owner@notifyflow.local"),
            "corr-2001");

        Assert.Equal("SKU-100", result.Sku);
        Assert.Single(publisher.Published);
        Assert.Equal(TemplateCodes.ProductCreated, publisher.Published[0].TemplateCode);
        Assert.Equal("ProductService", publisher.Published[0].SourceService);
    }
}
