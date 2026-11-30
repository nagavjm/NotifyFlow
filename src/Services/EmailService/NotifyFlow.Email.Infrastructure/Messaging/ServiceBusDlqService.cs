using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotifyFlow.Common.Messaging;
using NotifyFlow.Email.Application.Interfaces;

namespace NotifyFlow.Email.Infrastructure.Messaging;

public sealed class ServiceBusDlqService : IServiceBusDlqService
{
    private readonly ServiceBusOptions _options;
    private readonly ILogger<ServiceBusDlqService> _logger;

    public ServiceBusDlqService(IOptions<ServiceBusOptions> options, ILogger<ServiceBusDlqService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<DeadLetterMessageDto>> PeekDeadLettersAsync(int maxMessages = 50, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            return [];
        }

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));

            await using var client = new ServiceBusClient(_options.ConnectionString);
            await using var receiver = client.CreateReceiver(
                _options.TopicName,
                _options.EmailSubscriptionName,
                new ServiceBusReceiverOptions { SubQueue = SubQueue.DeadLetter });

            var messages = await receiver.PeekMessagesAsync(maxMessages, cancellationToken: timeoutCts.Token);
            return messages.Select(m => new DeadLetterMessageDto(
                m.SequenceNumber,
                m.MessageId,
                m.CorrelationId,
                m.DeadLetterReason,
                m.DeadLetterErrorDescription,
                m.DeliveryCount,
                m.EnqueuedTime,
                m.Body.ToString())).ToList();
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Timed out or canceled while peeking Service Bus DLQ.");
            return [];
        }
        catch (ServiceBusException ex)
        {
            _logger.LogWarning(ex, "Service Bus error while peeking DLQ.");
            return [];
        }
    }

    public async Task<bool> ReplayAsync(long sequenceNumber, string actor, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            return false;
        }

        await using var client = new ServiceBusClient(_options.ConnectionString);
        await using var receiver = client.CreateReceiver(
            _options.TopicName,
            _options.EmailSubscriptionName,
            new ServiceBusReceiverOptions { SubQueue = SubQueue.DeadLetter, ReceiveMode = ServiceBusReceiveMode.PeekLock });
        await using var sender = client.CreateSender(_options.TopicName);

        var batch = await receiver.ReceiveMessagesAsync(50, TimeSpan.FromSeconds(3), cancellationToken);
        var target = batch.FirstOrDefault(m => m.SequenceNumber == sequenceNumber);

        foreach (var other in batch.Where(m => m.SequenceNumber != sequenceNumber))
        {
            await receiver.AbandonMessageAsync(other, cancellationToken: cancellationToken);
        }

        if (target is null)
        {
            return false;
        }

        var replayed = new ServiceBusMessage(target.Body)
        {
            MessageId = target.MessageId,
            CorrelationId = target.CorrelationId,
            ContentType = target.ContentType,
            Subject = target.Subject
        };
        replayed.ApplicationProperties["ReplayedBy"] = actor;
        replayed.ApplicationProperties["ReplayedAtUtc"] = DateTime.UtcNow.ToString("O");

        await sender.SendMessageAsync(replayed, cancellationToken);
        await receiver.CompleteMessageAsync(target, cancellationToken);

        _logger.LogInformation("Replayed DLQ message {MessageId} (Seq={SequenceNumber}) by {Actor}", target.MessageId, sequenceNumber, actor);
        return true;
    }
}
