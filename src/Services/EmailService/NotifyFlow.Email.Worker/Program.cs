using NotifyFlow.Email.Infrastructure;
using NotifyFlow.Email.Worker.Workers;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddEmailInfrastructure(builder.Configuration);
builder.Services.AddHostedService<ServiceBusEmailConsumerWorker>();

var host = builder.Build();
host.Run();
