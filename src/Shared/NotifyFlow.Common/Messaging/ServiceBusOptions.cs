using NotifyFlow.Messaging.Contracts.Constants;

namespace NotifyFlow.Common.Messaging;

public sealed class ServiceBusOptions
{
    public const string SectionName = "ServiceBus";

    public string ConnectionString { get; set; } = string.Empty;
    public string TopicName { get; set; } = MessagingConstants.NotificationEventsTopic;
    public string EmailSubscriptionName { get; set; } = MessagingConstants.EmailSubscription;
    public string AuditSubscriptionName { get; set; } = MessagingConstants.AuditSubscription;
    public int MaxConcurrentCalls { get; set; } = 5;
    public int MaxDeliveryCount { get; set; } = 5;
}
