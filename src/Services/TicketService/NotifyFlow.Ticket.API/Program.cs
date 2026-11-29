using NotifyFlow.Common.Extensions;
using NotifyFlow.Common.Middleware;
using NotifyFlow.Observability;
using NotifyFlow.Ticket.Application;
using NotifyFlow.Ticket.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddNotifyFlowSerilog("TicketService");

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddNotifyFlowJwtAuth(builder.Configuration);
builder.Services.AddTicketApplication();
builder.Services.AddTicketInfrastructure(builder.Configuration);

var app = builder.Build();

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
