using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NotifyFlow.Common.Messaging;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Infrastructure.Messaging;
using NotifyFlow.Email.Infrastructure.Persistence;

namespace NotifyFlow.Email.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddEmailInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("EmailDb")
            ?? "Server=localhost,1433;Database=EmailDB;User Id=sa;Password=NotifyFlow_Dev123!;TrustServerCertificate=True;";
        services.AddDbContext<EmailDbContext>(options => options.UseSqlServer(connectionString));

        services.Configure<ServiceBusOptions>(configuration.GetSection(ServiceBusOptions.SectionName));
        services.AddScoped<IEmailEventHandler, IdempotentEmailEventHandler>();
        services.AddScoped<IServiceBusDlqService, ServiceBusDlqService>();

        return services;
    }
}
