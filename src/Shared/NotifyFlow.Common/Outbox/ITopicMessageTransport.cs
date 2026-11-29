namespace NotifyFlow.Common.Outbox;

public interface ITopicMessageTransport
{
    Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken = default);
}
