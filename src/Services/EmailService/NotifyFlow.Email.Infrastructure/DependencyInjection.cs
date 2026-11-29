using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NotifyFlow.Common.Messaging;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Email.Infrastructure.Messaging;
using NotifyFlow.Email.Infrastructure.Persistence;
using NotifyFlow.Email.Infrastructure.Providers;
using NotifyFlow.Email.Infrastructure.Quota;
using NotifyFlow.Email.Infrastructure.Reconciliation;
using NotifyFlow.Email.Infrastructure.Services;
using NotifyFlow.Email.Infrastructure.Templates;
using NotifyFlow.Email.Infrastructure.Webhooks;

namespace NotifyFlow.Email.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddEmailInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("EmailDb")
            ?? "Server=localhost,1433;Database=EmailDB;User Id=sa;Password=NotifyFlow_Dev123!;TrustServerCertificate=True;";
        services.AddDbContext<EmailDbContext>(options => options.UseSqlServer(connectionString));

        services.Configure<ServiceBusOptions>(configuration.GetSection(ServiceBusOptions.SectionName));
        services.Configure<QuotaOptions>(configuration.GetSection(QuotaOptions.SectionName));
        var brevoSection = configuration.GetSection(BrevoOptions.SectionName);
        services.Configure<BrevoOptions>(brevoSection);

        var useMock = brevoSection.GetValue("UseMockProvider", true);
        if (useMock)
        {
            services.AddScoped<IEmailProvider, MockEmailProvider>();
        }
        else
        {
            services.AddHttpClient<IEmailProvider, BrevoEmailProvider>((sp, client) =>
            {
                var opts = brevoSection.Get<BrevoOptions>() ?? new BrevoOptions();
                client.BaseAddress = new Uri(opts.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(opts.TimeoutSeconds);
            });
        }

        services.AddSingleton<ITemplateEngine, ScribanTemplateEngine>();
        services.AddScoped<ITemplateService, TemplateService>();
        services.AddScoped<IEmailQueryService, EmailQueryService>();
        services.AddScoped<IProviderQuotaMonitor, ProviderQuotaMonitor>();
        services.AddScoped<IBrevoWebhookService, BrevoWebhookService>();
        services.AddScoped<IUnknownReconciliationService, UnknownReconciliationService>();
        services.AddScoped<IAdminDashboardService, AdminDashboardService>();
        services.AddScoped<IEmailEventHandler, IdempotentEmailEventHandler>();
        services.AddScoped<IServiceBusDlqService, ServiceBusDlqService>();

        return services;
    }
}
