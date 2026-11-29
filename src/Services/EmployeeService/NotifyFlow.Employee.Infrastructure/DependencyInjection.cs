using Microsoft.Extensions.DependencyInjection;
using NotifyFlow.Employee.Application.Services;
using NotifyFlow.Employee.Domain.Interfaces;
using NotifyFlow.Employee.Infrastructure.Persistence;

namespace NotifyFlow.Employee.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddEmployeeInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IEmployeeRepository, InMemoryEmployeeRepository>();
        services.AddScoped<IEmployeeEventPublisher, LoggingEmployeeEventPublisher>();
        return services;
    }
}
