using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NotifyFlow.Product.Application.Services;
using NotifyFlow.Product.Application.Validators;

namespace NotifyFlow.Product.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddProductApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<CreateProductRequestValidator>();
        services.AddScoped<IProductService, ProductServiceImpl>();
        return services;
    }
}
