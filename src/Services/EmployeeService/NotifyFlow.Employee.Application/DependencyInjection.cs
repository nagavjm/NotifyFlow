using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NotifyFlow.Employee.Application.Services;
using NotifyFlow.Employee.Application.Validators;

namespace NotifyFlow.Employee.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddEmployeeApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<CreateEmployeeRequestValidator>();
        services.AddScoped<IEmployeeService, EmployeeServiceImpl>();
        return services;
    }
}
