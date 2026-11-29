using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NotifyFlow.Common.Outbox;

namespace NotifyFlow.Common.Messaging;

public static class ServiceBusTopicTransportExtensions
{
    public static IServiceCollection AddNotifyFlowTopicTransport(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(ServiceBusOptions.SectionName);
        services.Configure<ServiceBusOptions>(section);

        var connectionString = section.GetValue<string>("ConnectionString");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddSingleton<ITopicMessageTransport, ServiceBusTopicMessageTransport>();
        }
        else
        {
            services.AddSingleton<ITopicMessageTransport, LoggingTopicMessageTransport>();
        }

        return services;
    }
}
