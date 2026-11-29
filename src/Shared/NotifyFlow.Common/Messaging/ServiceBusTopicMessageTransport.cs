using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotifyFlow.Common.Outbox;

namespace NotifyFlow.Common.Messaging;

public sealed class ServiceBusTopicMessageTransport : ITopicMessageTransport, IAsyncDisposable
{
    private readonly ServiceBusClient _client;
    private readonly ServiceBusSender _sender;
    private readonly ILogger<ServiceBusTopicMessageTransport> _logger;

    public ServiceBusTopicMessageTransport(
        IOptions<ServiceBusOptions> options,
        ILogger<ServiceBusTopicMessageTransport> logger)
    {
        var opts = options.Value;
        _client = new ServiceBusClient(opts.ConnectionString);
        _sender = _client.CreateSender(opts.TopicName);
        _logger = logger;
    }

    public async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken = default)
    {
        var sbMessage = new ServiceBusMessage(message.Payload)
        {
            MessageId = message.EventId,
            CorrelationId = message.CorrelationId,
            ContentType = "application/json",
            Subject = message.EventType
        };

        await _sender.SendMessageAsync(sbMessage, cancellationToken);

        _logger.LogInformation(
            "Published OutboxMessage {EventId} to Service Bus Topic {TopicName} (CorrelationId={CorrelationId})",
            message.EventId, _sender.EntityPath, message.CorrelationId);
    }

    public async ValueTask DisposeAsync()
    {
        await _sender.DisposeAsync();
        await _client.DisposeAsync();
    }
}
