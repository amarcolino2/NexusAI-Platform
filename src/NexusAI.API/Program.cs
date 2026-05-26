using NexusAI.Modules.Identity.Infrastructure;
using NexusAI.Modules.KnowledgeBase.Infrastructure;
using NexusAI.Modules.Embeddings.Infrastructure;
using NexusAI.Modules.Conversation.Infrastructure;
using NexusAI.Modules.AIOrchestration.Infrastructure;
using NexusAI.Modules.PromptManagement.Infrastructure;
using NexusAI.Modules.Observability.Infrastructure;
using NexusAI.API.Middleware;
using NexusAI.API.Extensions;
using NexusAI.SharedKernel.Observability;
using Serilog;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using HealthChecks.UI.Client;
using MediatR;

var builder = WebApplication.CreateBuilder(args);

// ── Serilog ──────────────────────────────────────────────────────────────────
builder.Host.UseSerilog((ctx, lc) => lc
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithEnvironmentName()
    .Enrich.WithThreadId()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
    .WriteTo.Seq(ctx.Configuration["Seq:ServerUrl"] ?? "http://localhost:5341"));

// ── Services ─────────────────────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddHttpContextAccessor();

// Register correlation ID provider (HTTP-scoped)
builder.Services.AddScoped<ICorrelationIdProvider, HttpContextCorrelationIdProvider>();

builder.Services.AddNexusSwagger();
builder.Services.AddNexusAuthentication(builder.Configuration);
builder.Services.AddNexusAuthorization();
builder.Services.AddNexusRateLimiting();
builder.Services.AddNexusHealthChecks(builder.Configuration);
builder.Services.AddNexusOpenTelemetry(builder.Configuration);
builder.Services.AddNexusCors(builder.Configuration);

// ── Module Registration ───────────────────────────────────────────────────────
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddKnowledgeBaseModule(builder.Configuration);
builder.Services.AddEmbeddingsModule(builder.Configuration);
builder.Services.AddConversationModule(builder.Configuration);
builder.Services.AddAIOrchestrationModule(builder.Configuration);
builder.Services.AddPromptManagementModule(builder.Configuration);
builder.Services.AddObservabilityModule(builder.Configuration);

var app = builder.Build();

// ── Pipeline ──────────────────────────────────────────────────────────────────
// 1. Correlation ID — must be FIRST so all downstream middleware has a correlation ID
app.UseMiddleware<CorrelationIdMiddleware>();

// 2. Exception handler — wraps everything and includes correlationId in error body
app.UseMiddleware<ExceptionHandlingMiddleware>();

// 3. Serilog enrichment + request/response logging
app.UseSerilogRequestLogging(opts =>
{
    opts.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.000}ms";
    opts.EnrichDiagnosticContext = (diag, ctx) =>
    {
        diag.Set("CorrelationId", ctx.Items.TryGetValue(CorrelationIdMiddleware.ContextItemKey, out var cid) ? cid : "");
        diag.Set("UserAgent",     ctx.Request.Headers.UserAgent.ToString());
        diag.Set("ClientIp",      ctx.Connection.RemoteIpAddress?.ToString() ?? "");
    };
});
app.UseMiddleware<RequestLoggingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "NexusAI API v1"));
}

app.UseHttpsRedirection();
app.UseCors("NexusAI");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// ── Health checks ─────────────────────────────────────────────────────────────
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate      = check => check.Tags.Contains("ready"),
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate      = _ => false,   // liveness = just "am I up?"
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

// ── Prometheus scrape endpoint (/metrics) ─────────────────────────────────────
app.MapPrometheusScrapingEndpoint();

app.Run();

// Needed for WebApplicationFactory in integration tests
public partial class Program { }
