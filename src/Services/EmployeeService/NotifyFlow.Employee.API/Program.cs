using NotifyFlow.Common.Extensions;
using NotifyFlow.Common.Middleware;
using NotifyFlow.Employee.Application;
using NotifyFlow.Employee.Infrastructure;
using NotifyFlow.Observability;

var builder = WebApplication.CreateBuilder(args);

builder.AddNotifyFlowSerilog("EmployeeService");

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddNotifyFlowJwtAuth(builder.Configuration);
builder.Services.AddEmployeeApplication();
builder.Services.AddEmployeeInfrastructure(builder.Configuration);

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
