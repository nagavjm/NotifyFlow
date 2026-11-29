using Microsoft.Extensions.DependencyInjection;
using NotifyFlow.Product.Application.Services;
using NotifyFlow.Product.Domain.Interfaces;
using NotifyFlow.Product.Infrastructure.Persistence;

namespace NotifyFlow.Product.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddProductInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IProductRepository, InMemoryProductRepository>();
        services.AddScoped<IProductEventPublisher, LoggingProductEventPublisher>();
        return services;
    }
}
