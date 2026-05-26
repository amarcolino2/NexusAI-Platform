using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace NexusAI.SharedKernel.Observability;

/// <summary>
/// Centralised OpenTelemetry metrics for the NexusAI platform.
/// All instruments use the canonical "nexusai.*" namespace so they are
/// automatically picked up by the shared Prometheus exporter and Grafana dashboards.
/// </summary>
public static class NexusAIMetrics
{
    public static readonly string MeterName = "NexusAI";
    public static readonly string MeterVersion = "1.0.0";

    private static readonly Meter _meter = new(MeterName, MeterVersion);

    // ── RAG Pipeline ────────────────────────────────────────────────────────
    public static readonly Counter<long> RagQueriesTotal =
        _meter.CreateCounter<long>("nexusai.rag.queries.total", "queries",
            "Total RAG pipeline queries executed");

    public static readonly Histogram<double> RagLatencyMs =
        _meter.CreateHistogram<double>("nexusai.rag.latency.ms", "ms",
            "RAG pipeline end-to-end latency (cache-hit and miss)");

    public static readonly Histogram<double> RagContextLengthChars =
        _meter.CreateHistogram<double>("nexusai.rag.context.length", "chars",
            "Number of context characters assembled for each RAG query");

    // ── Embeddings ──────────────────────────────────────────────────────────
    public static readonly Counter<long> EmbeddingsGeneratedTotal =
        _meter.CreateCounter<long>("nexusai.embeddings.generated.total", "embeddings",
            "Total embedding vectors generated");

    public static readonly Histogram<double> EmbeddingLatencyMs =
        _meter.CreateHistogram<double>("nexusai.embeddings.latency.ms", "ms",
            "Embedding generation latency per batch");

    // ── Document Ingestion ──────────────────────────────────────────────────
    public static readonly Counter<long> DocumentsIngestedTotal =
        _meter.CreateCounter<long>("nexusai.documents.ingested.total", "documents",
            "Total documents successfully ingested (chunked + embedded)");

    public static readonly Counter<long> DocumentIngestionFailuresTotal =
        _meter.CreateCounter<long>("nexusai.documents.ingestion.failures.total", "failures",
            "Total document ingestion failures");

    public static readonly Histogram<double> DocumentIngestionLatencyMs =
        _meter.CreateHistogram<double>("nexusai.documents.ingestion.latency.ms", "ms",
            "Document ingestion end-to-end latency");

    public static readonly Histogram<double> DocumentChunksPerDocument =
        _meter.CreateHistogram<double>("nexusai.documents.chunks.per.document", "chunks",
            "Number of chunks produced per ingested document");

    // ── LLM Tokens ──────────────────────────────────────────────────────────
    public static readonly Counter<long> LlmTokensUsedTotal =
        _meter.CreateCounter<long>("nexusai.llm.tokens.total", "tokens",
            "Total LLM tokens consumed (prompt + completion)");

    public static readonly Counter<long> LlmPromptTokensTotal =
        _meter.CreateCounter<long>("nexusai.llm.prompt_tokens.total", "tokens",
            "Total LLM prompt tokens consumed");

    public static readonly Counter<long> LlmCompletionTokensTotal =
        _meter.CreateCounter<long>("nexusai.llm.completion_tokens.total", "tokens",
            "Total LLM completion tokens generated");

    public static readonly Counter<long> LlmRequestsTotal =
        _meter.CreateCounter<long>("nexusai.llm.requests.total", "requests",
            "Total LLM API requests made");

    public static readonly Counter<long> LlmErrorsTotal =
        _meter.CreateCounter<long>("nexusai.llm.errors.total", "errors",
            "Total LLM API errors (retried or failed)");

    public static readonly Histogram<double> LlmLatencyMs =
        _meter.CreateHistogram<double>("nexusai.llm.latency.ms", "ms",
            "LLM API call latency (time to first token for streaming; full round-trip otherwise)");

    // ── Semantic Cache ──────────────────────────────────────────────────────
    public static readonly Counter<long> CacheHitsTotal =
        _meter.CreateCounter<long>("nexusai.cache.hits.total", "hits",
            "Semantic cache hits (exact-match)");

    public static readonly Counter<long> CacheMissesTotal =
        _meter.CreateCounter<long>("nexusai.cache.misses.total", "misses",
            "Semantic cache misses");

    // ── Auth / Identity ─────────────────────────────────────────────────────
    public static readonly Counter<long> AuthEventsTotal =
        _meter.CreateCounter<long>("nexusai.auth.events.total", "events",
            "Authentication events (login, logout, refresh, failure)");

    // ── Conversations ───────────────────────────────────────────────────────
    public static readonly Counter<long> ConversationMessagesTotal =
        _meter.CreateCounter<long>("nexusai.conversation.messages.total", "messages",
            "Total conversation messages processed");

    // ── Vector Search ───────────────────────────────────────────────────────
    public static readonly Histogram<double> VectorSearchLatencyMs =
        _meter.CreateHistogram<double>("nexusai.vector_search.latency.ms", "ms",
            "Atlas Vector Search query latency");

    public static readonly Histogram<double> VectorSearchResultCount =
        _meter.CreateHistogram<double>("nexusai.vector_search.result.count", "chunks",
            "Number of chunks returned per vector search query");

    // ── Helper: record LLM usage in one call ────────────────────────────────
    public static void RecordLlmUsage(
        string provider, int promptTokens, int completionTokens, double latencyMs, bool error = false)
    {
        var tags = new TagList { { "provider", provider } };
        LlmRequestsTotal.Add(1, tags);
        LlmTokensUsedTotal.Add(promptTokens + completionTokens, tags);
        LlmPromptTokensTotal.Add(promptTokens, tags);
        LlmCompletionTokensTotal.Add(completionTokens, tags);
        LlmLatencyMs.Record(latencyMs, tags);
        if (error) LlmErrorsTotal.Add(1, tags);
    }
}
