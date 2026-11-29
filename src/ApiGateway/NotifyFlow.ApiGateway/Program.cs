using NotifyFlow.Common.Extensions;
using NotifyFlow.Common.Middleware;
using NotifyFlow.Observability;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration
    .AddJsonFile("ocelot.json", optional: false, reloadOnChange: true)
    .AddJsonFile($"ocelot.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true);
builder.AddNotifyFlowSerilog("ApiGateway");

builder.Services.AddControllers();
builder.Services.AddHealthChecks();
builder.Services.AddNotifyFlowJwtAuth(builder.Configuration);

builder.Services.AddCors(options =>
{
    options.AddPolicy("NotifyFlowCors", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                      ?? ["http://localhost:4200"];
        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .WithExposedHeaders(CorrelationIdMiddleware.HeaderName);
    });
});

builder.Services.AddOcelot(builder.Configuration);

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseCors("NotifyFlowCors");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

// Route /api/auth/* and /health locally before Ocelot catches downstream routes
app.MapWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/api/auth") &&
           !ctx.Request.Path.StartsWithSegments("/health"),
    subApp => subApp.UseOcelot().Wait());

app.Run();

public partial class Program;
