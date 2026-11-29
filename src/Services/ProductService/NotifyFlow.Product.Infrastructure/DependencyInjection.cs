using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NotifyFlow.Common.Outbox;
using NotifyFlow.Product.Application.Services;
using NotifyFlow.Product.Domain.Interfaces;
using NotifyFlow.Product.Infrastructure.Persistence;

namespace NotifyFlow.Product.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddProductInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("ProductDb")
            ?? "Server=localhost,1433;Database=ProductDB;User Id=sa;Password=NotifyFlow_Dev123!;TrustServerCertificate=True;";
        services.AddDbContext<ProductDbContext>(options => options.UseSqlServer(connectionString));

        services.AddScoped<IProductRepository, EfProductRepository>();
        services.AddScoped<IProductEventPublisher, OutboxProductEventPublisher>();

        services.TryAddScoped<ITopicMessageTransport, LoggingTopicMessageTransport>();
        services.AddScoped<OutboxProcessor<ProductDbContext>>();
        services.AddHostedService<OutboxPublisherBackgroundService<ProductDbContext>>();

        return services;
    }
}
