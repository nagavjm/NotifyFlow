using NotifyFlow.Email.Application.Interfaces;

namespace NotifyFlow.Email.Worker.Workers;

public sealed class WebhookAndReconciliationBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<WebhookAndReconciliationBackgroundService> _logger;

    public WebhookAndReconciliationBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<WebhookAndReconciliationBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("WebhookAndReconciliationBackgroundService started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var webhookService = scope.ServiceProvider.GetRequiredService<IBrevoWebhookService>();
                var reconciliationService = scope.ServiceProvider.GetRequiredService<IUnknownReconciliationService>();

                await webhookService.ProcessPendingEventsAsync(50, stoppingToken);
                await reconciliationService.RecoverStuckSendingAttemptsAsync(TimeSpan.FromMinutes(2), stoppingToken);
                await reconciliationService.EscalateUnresolvedUnknownsAsync(TimeSpan.FromMinutes(15), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in WebhookAndReconciliationBackgroundService.");
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }
}
