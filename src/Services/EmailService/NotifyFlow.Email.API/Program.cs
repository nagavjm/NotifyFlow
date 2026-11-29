using NotifyFlow.Common.Extensions;
using NotifyFlow.Common.Middleware;
using NotifyFlow.Email.Infrastructure;
using NotifyFlow.Email.Infrastructure.Persistence;
using NotifyFlow.Email.Infrastructure.Templates;
using NotifyFlow.Observability;

var builder = WebApplication.CreateBuilder(args);

builder.AddNotifyFlowSerilog("EmailService");

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddNotifyFlowJwtAuth(builder.Configuration);
builder.Services.AddEmailInfrastructure(builder.Configuration);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<EmailDbContext>();
    await DefaultTemplateSeeder.SeedDefaultsAsync(db);
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
