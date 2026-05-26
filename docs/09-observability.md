# Observability Architecture — NexusAI Platform

## Table of Contents

1. [Observability Philosophy](#1-observability-philosophy)
2. [OpenTelemetry Architecture](#2-opentelemetry-architecture)
3. [Metrics](#3-metrics)
4. [Distributed Tracing](#4-distributed-tracing)
5. [Structured Logging](#5-structured-logging)
6. [AI Token and Cost Monitoring](#6-ai-token-and-cost-monitoring)
7. [Dashboards and Alerting](#7-dashboards-and-alerting)
8. [Health Checks](#8-health-checks)
9. [SLO/SLA Monitoring](#9-slosla-monitoring)

---

## 1. Observability Philosophy

NexusAI Platform adopts the **Three Pillars of Observability** approach:

- **Metrics** — What is happening? (Prometheus + Grafana)
- **Traces** — Why is it happening? (OpenTelemetry + Jaeger)  
- **Logs** — What happened? (Structured JSON + log aggregation)

Additionally, as an AI platform, NexusAI adds a **fourth pillar**:

- **AI Observability** — LLM quality, token usage, cost, and RAG pipeline performance

### Observability as a First-Class Concern

Every AI operation is instrumented from the start:
- Every LLM call creates an OTel span with token usage attributes
- Every vector search creates a span with latency and hit count
- Every document ingestion creates a trace from upload to index completion
- Every cache hit/miss is tracked for cost optimization visibility

---

## 2. OpenTelemetry Architecture

### Instrumentation Setup (.NET)

```csharp
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource
        .AddService("nexusai-api", serviceVersion: AppVersion)
        .AddAttributes(new Dictionary<string, object>
        {
            ["deployment.environment"] = builder.Environment.EnvironmentName,
            ["service.namespace"] = "nexusai-platform"
        }))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation(options =>
        {
            options.RecordException = true;
            options.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health");
        })
        .AddHttpClientInstrumentation()
        .AddMongoDBInstrumentation()
        .AddRedisInstrumentation()
        .AddSource(NexusAIActivitySource.Name) // custom activities
        .AddOtlpExporter(opts => opts.Endpoint = new Uri(config["OTEL_ENDPOINT"]!)))
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddMeter(NexusAIMetrics.MeterName) // custom metrics
        .AddPrometheusExporter()
        .AddOtlpExporter());
```

### Custom Activity Source

```csharp
public static class NexusAIActivitySource
{
    public const string Name = "NexusAI.Platform";
    private static readonly ActivitySource Source = new(Name);

    public static Activity? StartRagPipelineActivity(string query, Guid knowledgeBaseId)
    {
        return Source.StartActivity("nexusai.rag_pipeline",
            ActivityKind.Internal,
            tags: new ActivityTagsCollection
            {
                ["nexusai.knowledge_base_id"] = knowledgeBaseId.ToString(),
                ["nexusai.query_length"] = query.Length,
                ["nexusai.operation"] = "rag_pipeline"
            });
    }

    public static Activity? StartLlmCallActivity(string provider, string model)
    {
        return Source.StartActivity("nexusai.llm_call",
            ActivityKind.Client,
            tags: new ActivityTagsCollection
            {
                ["nexusai.llm.provider"] = provider,
                ["nexusai.llm.model"] = model,
                ["nexusai.operation"] = "llm_call"
            });
    }

    public static Activity? StartVectorSearchActivity(Guid knowledgeBaseId, int topK)
    {
        return Source.StartActivity("nexusai.vector_search",
            ActivityKind.Client,
            tags: new ActivityTagsCollection
            {
                ["nexusai.knowledge_base_id"] = knowledgeBaseId.ToString(),
                ["nexusai.vector_search.top_k"] = topK,
                ["nexusai.operation"] = "vector_search"
            });
    }
}
```

---

## 3. Metrics

### Custom Metrics Definition

```csharp
public class NexusAIMetrics
{
    public const string MeterName = "NexusAI.Platform";
    private readonly Meter _meter;

    // LLM Metrics
    private readonly Counter<long> _llmRequestsTotal;
    private readonly Counter<long> _llmTokensTotal;
    private readonly Histogram<double> _llmLatencyMs;
    private readonly Counter<long> _llmErrorsTotal;

    // RAG Pipeline Metrics
    private readonly Histogram<double> _ragPipelineLatencyMs;
    private readonly Histogram<int> _ragRetrievedChunks;
    private readonly Histogram<double> _ragRelevanceScore;

    // Cache Metrics
    private readonly Counter<long> _cacheHits;
    private readonly Counter<long> _cacheMisses;

    // Document Processing Metrics
    private readonly Counter<long> _documentsIngested;
    private readonly Counter<long> _chunksCreated;
    private readonly Counter<long> _embeddingsGenerated;
    private readonly Histogram<double> _ingestionDurationMs;

    // API Metrics (in addition to auto-instrumentation)
    private readonly Counter<long> _apiErrorsTotal;

    public NexusAIMetrics(IMeterFactory meterFactory)
    {
        _meter = meterFactory.Create(MeterName);

        _llmRequestsTotal = _meter.CreateCounter<long>(
            "nexusai.llm.requests.total",
            description: "Total LLM requests by provider, model, and status");

        _llmTokensTotal = _meter.CreateCounter<long>(
            "nexusai.llm.tokens.total",
            description: "Total tokens consumed by provider and model");

        _llmLatencyMs = _meter.CreateHistogram<double>(
            "nexusai.llm.latency.milliseconds",
            unit: "ms",
            description: "LLM request latency distribution");

        _ragPipelineLatencyMs = _meter.CreateHistogram<double>(
            "nexusai.rag.pipeline.latency.milliseconds",
            unit: "ms",
            description: "End-to-end RAG pipeline latency");

        _ragRetrievedChunks = _meter.CreateHistogram<int>(
            "nexusai.rag.retrieved_chunks",
            description: "Number of chunks retrieved per query");

        _cacheHits = _meter.CreateCounter<long>(
            "nexusai.cache.hits.total",
            description: "Semantic cache hits");

        _cacheMisses = _meter.CreateCounter<long>(
            "nexusai.cache.misses.total",
            description: "Semantic cache misses");

        _documentsIngested = _meter.CreateCounter<long>(
            "nexusai.documents.ingested.total",
            description: "Total documents successfully ingested");
    }

    public void RecordLlmRequest(string provider, string model, int promptTokens, 
        int completionTokens, double latencyMs, bool success)
    {
        var tags = new TagList
        {
            { "provider", provider },
            { "model", model },
            { "status", success ? "success" : "error" }
        };

        _llmRequestsTotal.Add(1, tags);
        _llmTokensTotal.Add(promptTokens, new TagList 
            { { "provider", provider }, { "model", model }, { "token_type", "prompt" } });
        _llmTokensTotal.Add(completionTokens, new TagList 
            { { "provider", provider }, { "model", model }, { "token_type", "completion" } });
        _llmLatencyMs.Record(latencyMs, tags);
    }

    public void RecordCacheHit(Guid workspaceId, float similarityScore)
    {
        _cacheHits.Add(1, new TagList { { "workspace_id", workspaceId.ToString()[..8] } });
    }
}
```

### Prometheus Metrics Exposed

```
# LLM Metrics
nexusai_llm_requests_total{provider,model,status}         counter
nexusai_llm_tokens_total{provider,model,token_type}       counter
nexusai_llm_latency_milliseconds{provider,model}          histogram
nexusai_llm_errors_total{provider,model,error_type}       counter

# RAG Pipeline Metrics
nexusai_rag_pipeline_latency_milliseconds                  histogram
nexusai_rag_retrieved_chunks                               histogram
nexusai_rag_relevance_score                                histogram
nexusai_rag_time_to_first_token_milliseconds               histogram

# Cache Metrics
nexusai_cache_hits_total{workspace_id}                     counter
nexusai_cache_misses_total{workspace_id}                   counter
nexusai_cache_hit_ratio                                    gauge (derived)

# Document Processing
nexusai_documents_ingested_total{workspace_id,status}      counter
nexusai_chunks_created_total{workspace_id}                 counter
nexusai_embeddings_generated_total{provider,model}         counter
nexusai_ingestion_duration_milliseconds                    histogram

# API Metrics (ASP.NET auto-instrumentation)
http_server_request_duration_seconds{method,route,status}  histogram
http_server_active_requests                                 gauge
http_server_request_body_size_bytes                        histogram

# System Metrics (runtime instrumentation)
process_runtime_dotnet_gc_collections_count{generation}    counter
process_runtime_dotnet_gc_heap_size_bytes{generation}      gauge
process_runtime_dotnet_threadpool_threads_count            gauge
process_runtime_dotnet_exception_count                     counter
```

---

## 4. Distributed Tracing

### Trace Propagation

All services propagate trace context using W3C TraceContext standard (`traceparent` header):

```
nexusai-api (root span)
└── nexusai.http_request [GET /api/v1/conversations/{id}/messages]
    ├── nexusai.auth.validate_token
    ├── nexusai.rag_pipeline
    │   ├── nexusai.semantic_cache.lookup [CACHE MISS]
    │   ├── nexusai.embedding.generate_query [35ms]
    │   │   └── http.client [POST https://api.openai.com/v1/embeddings]
    │   ├── nexusai.vector_search [12ms]
    │   │   └── mongodb.aggregate [nexusai.embeddings.chunks]
    │   ├── nexusai.context_assembly [2ms]
    │   ├── nexusai.stream_dispatch
    │   │   └── http.client [POST http://nexus-stream/v1/stream/rag]
    │   └── nexusai.conversation.save_message [8ms]
    └── nexusai.semantic_cache.store [async, 5ms]
```

### Span Attributes (AI-Specific)

```csharp
// Enriching LLM spans with AI-specific attributes
using var activity = NexusAIActivitySource.StartLlmCallActivity(provider, model);

try
{
    var response = await provider.CompleteAsync(request, ct);

    activity?.SetTag("nexusai.llm.prompt_tokens", response.Usage.PromptTokens);
    activity?.SetTag("nexusai.llm.completion_tokens", response.Usage.CompletionTokens);
    activity?.SetTag("nexusai.llm.total_tokens", response.Usage.TotalTokens);
    activity?.SetTag("nexusai.llm.finish_reason", response.FinishReason);
    activity?.SetTag("nexusai.llm.latency_ms", response.Latency.TotalMilliseconds);
    activity?.SetTag("nexusai.llm.estimated_cost_usd", EstimateCost(response.Usage, model));
    activity?.SetStatus(ActivityStatusCode.Ok);

    return response;
}
catch (Exception ex)
{
    activity?.RecordException(ex);
    activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
    throw;
}
```

---

## 5. Structured Logging

### Log Format

All logs are emitted as structured JSON with correlation IDs:

```json
{
  "timestamp": "2026-05-25T10:00:00.000Z",
  "level": "Information",
  "message": "RAG pipeline completed",
  "service": "nexusai-api",
  "version": "1.0.0",
  "environment": "production",
  "trace_id": "4bf92f3577b34da6a3ce929d0e0e4736",
  "span_id": "00f067aa0ba902b7",
  "correlation_id": "req-uuid-v4",
  "user_id": "usr-uuid",
  "workspace_id": "ws-uuid",
  "properties": {
    "knowledge_base_id": "kb-uuid",
    "conversation_id": "conv-uuid",
    "retrieved_chunks": 5,
    "total_tokens": 2527,
    "provider": "openai",
    "model": "gpt-4o-mini",
    "pipeline_latency_ms": 1842,
    "cache_hit": false
  }
}
```

### Serilog Configuration

```csharp
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .MinimumLevel.Override("System.Net.Http", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithEnvironmentName()
    .Enrich.WithProperty("Service", "nexusai-api")
    .Enrich.WithProperty("Version", AppVersion)
    .WriteTo.Console(new JsonFormatter())
    .WriteTo.OpenTelemetry(options =>
    {
        options.Endpoint = config["OTEL_ENDPOINT"];
        options.Protocol = OtlpProtocol.GrpcProtobuf;
    })
    .CreateLogger();
```

### Correlation ID Middleware

```csharp
public class CorrelationIdMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var correlationId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault()
            ?? Guid.NewGuid().ToString();

        context.Response.Headers["X-Correlation-ID"] = correlationId;

        using (LogContext.PushProperty("CorrelationId", correlationId))
        using (LogContext.PushProperty("RequestPath", context.Request.Path))
        using (LogContext.PushProperty("RequestMethod", context.Request.Method))
        {
            await next(context);
        }
    }
}
```

---

## 6. AI Token and Cost Monitoring

### Token Usage Tracking

```csharp
public class TokenUsageTracker : ITokenUsageTracker
{
    // Called after every LLM interaction
    public async Task RecordAsync(TokenUsageRecord record, CancellationToken ct)
    {
        // 1. Persist to MongoDB for historical analysis
        await _repository.SaveAsync(new TokenUsageDocument
        {
            WorkspaceId = record.WorkspaceId,
            UserId = record.UserId,
            ConversationId = record.ConversationId,
            Provider = record.Provider,
            ModelName = record.ModelName,
            PromptTokens = record.PromptTokens,
            CompletionTokens = record.CompletionTokens,
            TotalTokens = record.TotalTokens,
            EstimatedCostUsd = CalculateCost(record),
            RecordedAt = DateTime.UtcNow
        }, ct);

        // 2. Update workspace monthly counter in Redis (fast quota check)
        await _redis.IncrByAsync(
            $"nexusai:quotas:{record.WorkspaceId}:tokens:{DateTime.UtcNow:yyyyMM}",
            record.TotalTokens);

        // 3. Emit metrics
        _metrics.RecordLlmRequest(record.Provider, record.ModelName,
            record.PromptTokens, record.CompletionTokens, record.LatencyMs, true);

        // 4. Check and alert if approaching budget
        await CheckBudgetAlertAsync(record.WorkspaceId, ct);
    }

    private static decimal CalculateCost(TokenUsageRecord record) =>
        record.Provider switch
        {
            "openai" => record.ModelName switch
            {
                "gpt-4o"          => (record.PromptTokens / 1_000_000m * 5.00m)
                                   + (record.CompletionTokens / 1_000_000m * 15.00m),
                "gpt-4o-mini"     => (record.PromptTokens / 1_000_000m * 0.15m)
                                   + (record.CompletionTokens / 1_000_000m * 0.60m),
                "text-embedding-3-small" => record.PromptTokens / 1_000_000m * 0.02m,
                _ => 0m
            },
            "ollama" => 0m, // local, no cost
            _ => 0m
        };
}
```

### Cost Monitoring Dashboard (Grafana)

```json
// Grafana panel: Monthly spend by workspace
{
  "title": "Monthly Token Spend (USD)",
  "type": "timeseries",
  "targets": [
    {
      "expr": "sum(rate(nexusai_llm_tokens_total{token_type='completion'}[24h])) by (workspace_id) * on(model) group_left nexusai_model_cost_per_token"
    }
  ]
}
```

---

## 7. Dashboards and Alerting

### Grafana Dashboard Panels

#### Platform Overview Dashboard
- Request rate (RPS) — last 1h, 24h, 7d
- P50/P95/P99 API latency
- Error rate by endpoint
- Active conversations
- Cache hit rate
- Documents indexed today

#### AI Performance Dashboard
- LLM requests per minute by provider
- Token usage per hour by workspace
- Average RAG pipeline latency (breakdown by phase)
- Time to first token distribution
- LLM error rate by provider
- Retrieval relevance score distribution

#### Cost Monitoring Dashboard
- Total spend today / this month
- Spend by workspace (top 10)
- Spend by model
- Cost per conversation
- Cache savings (avoided cost)
- Projected monthly spend

#### Infrastructure Dashboard
- CPU/Memory per pod
- MongoDB operation latency (read/write)
- Redis memory usage and hit rate
- Go goroutine count
- .NET GC pressure

### Alerting Rules

```yaml
# prometheus/alerts.yml
groups:
  - name: nexusai-platform
    rules:
      - alert: HighApiLatencyP95
        expr: histogram_quantile(0.95, rate(http_server_request_duration_seconds_bucket[5m])) > 1.0
        for: 5m
        labels:
          severity: warning
        annotations:
          summary: "API P95 latency > 1 second"

      - alert: LlmHighErrorRate
        expr: rate(nexusai_llm_errors_total[5m]) / rate(nexusai_llm_requests_total[5m]) > 0.05
        for: 2m
        labels:
          severity: critical
        annotations:
          summary: "LLM error rate exceeds 5%"

      - alert: CacheLowHitRate
        expr: nexusai_cache_hits_total / (nexusai_cache_hits_total + nexusai_cache_misses_total) < 0.2
        for: 30m
        labels:
          severity: warning
        annotations:
          summary: "Semantic cache hit rate below 20%"

      - alert: IngestionQueueBacklog
        expr: redis_stream_length{stream="nexusai:jobs:ingestion"} > 500
        for: 10m
        labels:
          severity: warning
        annotations:
          summary: "Document ingestion queue has > 500 pending jobs"

      - alert: MonthlyTokenBudget80Percent
        expr: nexusai_workspace_token_usage_percent > 80
        labels:
          severity: warning
        annotations:
          summary: "Workspace {{ $labels.workspace_id }} at 80% of monthly token budget"
```

---

## 8. Health Checks

```csharp
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy())
    .AddMongoDb(config["MONGODB_CONNECTION_STRING"]!, name: "mongodb",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["db", "mongodb"])
    .AddRedis(config["REDIS_CONNECTION_STRING"]!, name: "redis",
        failureStatus: HealthStatus.Degraded,
        tags: ["cache", "redis"])
    .AddUrlGroup(new Uri($"{config["NEXUS_STREAM_URL"]}/health"),
        name: "nexus-stream",
        failureStatus: HealthStatus.Degraded)
    .AddCheck<OpenAIHealthCheck>("openai-provider", tags: ["ai", "external"])
    .AddCheck<OllamaHealthCheck>("ollama-provider", tags: ["ai", "local"]);

// Separate endpoints for k8s probes
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Name == "self"
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("db") || check.Tags.Contains("cache"),
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});

app.MapHealthChecks("/health/startup", new HealthCheckOptions
{
    Predicate = _ => true,
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
});
```

---

## 9. SLO/SLA Monitoring

### Service Level Objectives

| SLO | Target | Measurement Window |
|-----|--------|-------------------|
| API Availability | 99.9% | Rolling 30 days |
| API Latency P95 | < 500ms | Rolling 1 hour |
| RAG Pipeline P95 | < 3000ms | Rolling 1 hour |
| Time to First Token P95 | < 1000ms | Rolling 1 hour |
| Document Ingestion Success | > 99% | Rolling 24 hours |
| Streaming Error Rate | < 0.1% | Rolling 1 hour |

### Error Budget Tracking

```yaml
# Grafana SLO dashboard query
# Error budget burn rate (30-day window)
error_budget_burn_rate = 
  (1 - availability_last_1h) / (1 - slo_target_0.999)
```

**Alert when burn rate > 14.4x** (fast burn: 1h window depletes 5% of 30-day budget)  
**Alert when burn rate > 6x** (slow burn: 6h window depletes 5% of 30-day budget)
