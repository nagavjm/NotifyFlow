using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NotifyFlow.Common.Outbox;
using NotifyFlow.Employee.Application.Services;
using NotifyFlow.Employee.Domain.Interfaces;
using NotifyFlow.Employee.Infrastructure.Persistence;

namespace NotifyFlow.Employee.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddEmployeeInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("EmployeeDb")
            ?? "Server=localhost,1433;Database=EmployeeDB;User Id=sa;Password=NotifyFlow_Dev123!;TrustServerCertificate=True;";
        services.AddDbContext<EmployeeDbContext>(options => options.UseSqlServer(connectionString));

        services.AddScoped<IEmployeeRepository, EfEmployeeRepository>();
        services.AddScoped<IEmployeeEventPublisher, OutboxEmployeeEventPublisher>();

        services.TryAddScoped<ITopicMessageTransport, LoggingTopicMessageTransport>();
        services.AddScoped<OutboxProcessor<EmployeeDbContext>>();
        services.AddHostedService<OutboxPublisherBackgroundService<EmployeeDbContext>>();

        return services;
    }
}
