using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NotifyFlow.Common.Outbox;
using NotifyFlow.Ticket.Application.Services;
using NotifyFlow.Ticket.Domain.Interfaces;
using NotifyFlow.Ticket.Infrastructure.Persistence;

namespace NotifyFlow.Ticket.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTicketInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("TicketDb")
            ?? "Server=localhost,1433;Database=TicketDB;User Id=sa;Password=NotifyFlow_Dev123!;TrustServerCertificate=True;";
        services.AddDbContext<TicketDbContext>(options => options.UseSqlServer(connectionString));

        services.AddScoped<ITicketRepository, EfTicketRepository>();
        services.AddScoped<ITicketEventPublisher, OutboxTicketEventPublisher>();

        services.TryAddScoped<ITopicMessageTransport, LoggingTopicMessageTransport>();
        services.AddScoped<OutboxProcessor<TicketDbContext>>();
        services.AddHostedService<OutboxPublisherBackgroundService<TicketDbContext>>();

        return services;
    }
}
