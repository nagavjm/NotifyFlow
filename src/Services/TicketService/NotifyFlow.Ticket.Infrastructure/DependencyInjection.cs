using Microsoft.Extensions.DependencyInjection;
using NotifyFlow.Ticket.Application.Services;
using NotifyFlow.Ticket.Domain.Interfaces;
using NotifyFlow.Ticket.Infrastructure.Persistence;

namespace NotifyFlow.Ticket.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTicketInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<ITicketRepository, InMemoryTicketRepository>();
        services.AddScoped<ITicketEventPublisher, LoggingTicketEventPublisher>();
        return services;
    }
}
