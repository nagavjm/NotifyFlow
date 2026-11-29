using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NotifyFlow.Ticket.Application.Services;
using NotifyFlow.Ticket.Application.Validators;

namespace NotifyFlow.Ticket.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTicketApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<CreateTicketRequestValidator>();
        services.AddScoped<ITicketService, TicketServiceImpl>();
        return services;
    }
}
