using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Options;
using NotifyFlow.Common.Messaging;
using NotifyFlow.Email.Application.Interfaces;
using NotifyFlow.Messaging.Contracts.Events;

namespace NotifyFlow.Email.Worker.Workers;

public sealed class ServiceBusEmailConsumerWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ServiceBusOptions _options;
    private readonly ILogger<ServiceBusEmailConsumerWorker> _logger;
    private ServiceBusClient? _client;
    private ServiceBusProcessor? _processor;

    public ServiceBusEmailConsumerWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<ServiceBusOptions> options,
        ILogger<ServiceBusEmailConsumerWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            _logger.LogWarning("ServiceBus:ConnectionString is not configured. Email consumer is idle.");
            return;
        }

        _client = new ServiceBusClient(_options.ConnectionString);
        _processor = _client.CreateProcessor(
            _options.TopicName,
            _options.EmailSubscriptionName,
            new ServiceBusProcessorOptions
            {
                ReceiveMode = ServiceBusReceiveMode.PeekLock,
                AutoCompleteMessages = false,
                MaxConcurrentCalls = _options.MaxConcurrentCalls
            });

        _processor.ProcessMessageAsync += HandleMessageAsync;
        _processor.ProcessErrorAsync += HandleErrorAsync;

        await _processor.StartProcessingAsync(stoppingToken);
        _logger.LogInformation(
            "ServiceBusEmailConsumerWorker started on Topic={TopicName}, Subscription={SubscriptionName} (PeekLock).",
            _options.TopicName, _options.EmailSubscriptionName);

        await Task.Delay(Timeout.Infinite, stoppingToken).ContinueWith(_ => { }, CancellationToken.None);
    }

    private async Task HandleMessageAsync(ProcessMessageEventArgs args)
    {
        var messageId = args.Message.MessageId;
        EmailRequestedEvent? @event;

        try
        {
            @event = JsonSerializer.Deserialize<EmailRequestedEvent>(args.Message.Body.ToString());
            if (@event is null)
            {
                await args.DeadLetterMessageAsync(args.Message, "DeserializationFailed", "Payload deserialized to null.", args.CancellationToken);
                return;
            }
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Invalid JSON in Service Bus message {MessageId}", messageId);
            await args.DeadLetterMessageAsync(args.Message, "InvalidJson", ex.Message, args.CancellationToken);
            return;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<IEmailEventHandler>();
            var result = await handler.HandleAsync(@event, messageId, args.Message.DeliveryCount, args.CancellationToken);

            switch (result.Disposition)
            {
                case MessageDisposition.Complete:
                    await args.CompleteMessageAsync(args.Message, args.CancellationToken);
                    break;
                case MessageDisposition.DeadLetter:
                    await args.DeadLetterMessageAsync(
                        args.Message,
                        result.Reason ?? "PermanentFailure",
                        result.ErrorDescription ?? "Message moved to DLQ.",
                        args.CancellationToken);
                    break;
                case MessageDisposition.Abandon:
                    if (args.Message.DeliveryCount >= _options.MaxDeliveryCount)
                    {
                        await args.DeadLetterMessageAsync(
                            args.Message,
                            "MaxDeliveryCountExceeded",
                            result.ErrorDescription ?? "Exceeded maximum delivery attempts.",
                            args.CancellationToken);
                    }
                    else
                    {
                        await args.AbandonMessageAsync(args.Message, cancellationToken: args.CancellationToken);
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception processing message {MessageId}", messageId);
            if (args.Message.DeliveryCount >= _options.MaxDeliveryCount)
            {
                await args.DeadLetterMessageAsync(args.Message, "UnhandledException", ex.Message, args.CancellationToken);
            }
            else
            {
                await args.AbandonMessageAsync(args.Message, cancellationToken: args.CancellationToken);
            }
        }
    }

    private Task HandleErrorAsync(ProcessErrorEventArgs args)
    {
        _logger.LogError(args.Exception, "Service Bus processor error on {EntityPath} ({ErrorSource})", args.EntityPath, args.ErrorSource);
        return Task.CompletedTask;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_processor is not null)
        {
            await _processor.StopProcessingAsync(cancellationToken);
            await _processor.DisposeAsync();
        }
        if (_client is not null)
        {
            await _client.DisposeAsync();
        }
        await base.StopAsync(cancellationToken);
    }
}
