using NotifyFlow.Email.Infrastructure;
using NotifyFlow.Email.Infrastructure.Persistence;
using NotifyFlow.Email.Infrastructure.Templates;
using NotifyFlow.Email.Worker.Workers;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddEmailInfrastructure(builder.Configuration);
builder.Services.AddHostedService<ServiceBusEmailConsumerWorker>();
builder.Services.AddHostedService<WebhookAndReconciliationBackgroundService>();

var host = builder.Build();

using (var scope = host.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<EmailDbContext>();
    await DefaultTemplateSeeder.SeedDefaultsAsync(db);
}

host.Run();
