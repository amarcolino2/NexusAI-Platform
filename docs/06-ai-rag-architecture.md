# AI/RAG Architecture — NexusAI Platform

## Table of Contents

1. [RAG Architecture Overview](#1-rag-architecture-overview)
2. [Chunking Strategy](#2-chunking-strategy)
3. [Embedding Strategy](#3-embedding-strategy)
4. [Retrieval Pipeline](#4-retrieval-pipeline)
5. [Prompt Orchestration](#5-prompt-orchestration)
6. [Context Management](#6-context-management)
7. [Semantic Caching](#7-semantic-caching)
8. [LLM Provider Abstraction](#8-llm-provider-abstraction)
9. [Advanced RAG Patterns](#9-advanced-rag-patterns)

---

## 1. RAG Architecture Overview

The NexusAI RAG pipeline implements a **modular, configurable pipeline** with four distinct phases:

```
┌────────────────────────────────────────────────────────────────────┐
│                    RAG Pipeline Architecture                        │
│                                                                    │
│  OFFLINE (Indexing Phase)                                          │
│  ─────────────────────────────────────────────────────────────    │
│                                                                    │
│  Document → Parse → Chunk → Embed → Index (MongoDB Vector Search) │
│                                                                    │
│  ONLINE (Query Phase)                                              │
│  ─────────────────────────────────────────────────────────────    │
│                                                                    │
│  Query                                                             │
│    │                                                               │
│    ├──▶ [Semantic Cache Check] ──(hit)──▶ Return Cached Response  │
│    │                                                               │
│    ├──▶ [Query Transform]     Optional: HyDE, Step-back, Expand   │
│    │                                                               │
│    ├──▶ [Embed Query]         text-embedding-3-small              │
│    │                                                               │
│    ├──▶ [Retrieve]            Vector Search → Top-K chunks        │
│    │                                                               │
│    ├──▶ [Re-rank]             Optional: Cross-encoder reranking   │
│    │                                                               │
│    ├──▶ [Augment]             Assemble prompt with context        │
│    │                                                               │
│    ├──▶ [Generate]            LLM call (streaming or batch)       │
│    │                                                               │
│    └──▶ [Post-process]        Citation extraction, cache write    │
│                                                                    │
└────────────────────────────────────────────────────────────────────┘
```

---

## 2. Chunking Strategy

### Strategy Selection Logic

```csharp
public interface IChunkingStrategy
{
    Task<IReadOnlyList<TextChunk>> ChunkAsync(
        string text, 
        ChunkingConfiguration config, 
        CancellationToken ct);
}

public enum ChunkingStrategyType
{
    Fixed,          // Split at fixed token count with overlap
    Recursive,      // Split by separator hierarchy
    Semantic,       // Cluster by semantic similarity
    Markdown,       // Respect markdown headers and code blocks
    Sentence        // Split at sentence boundaries
}
```

### Fixed-Size Chunking

Split text at exactly `chunkSize` tokens with `chunkOverlap` overlap. Simple, fast, predictable.

```
Text: [AAAAAAAAAAAAAAAAAA BBBBBBBBBBBBBBBBB CCCCCCCCCCCCCCCC]
ChunkSize=512, Overlap=64

Chunk 1: [AAAAAAAAAAAAAAAAAA BBBBB]  (512 tokens)
Chunk 2:                [BBBBBBBBBBBBBBBBB CCCC]  (512 tokens, 64 overlap)
Chunk 3:                                     [CCCCCCCCCC]  (remainder)
```

**Best for**: Structured documents with consistent density (legal contracts, policies)

### Recursive Character Chunking

Splits using a hierarchy of separators: `\n\n` → `\n` → `. ` → ` `. Prefers natural boundaries.

```csharp
public class RecursiveChunkingStrategy : IChunkingStrategy
{
    private static readonly string[] DefaultSeparators = 
        ["\n\n", "\n", ". ", "! ", "? ", "; ", ", ", " "];

    public async Task<IReadOnlyList<TextChunk>> ChunkAsync(
        string text, ChunkingConfiguration config, CancellationToken ct)
    {
        return RecursiveSplit(text, DefaultSeparators, config.ChunkSize, config.ChunkOverlap);
    }

    private IReadOnlyList<TextChunk> RecursiveSplit(
        string text, string[] separators, int chunkSize, int overlap)
    {
        // Try each separator in order
        // If chunk still too large, recurse with next separator
        // Track original position for page number mapping
    }
}
```

**Best for**: General text documents, articles, manuals (default strategy)

### Semantic Chunking

Groups sentences into chunks based on embedding similarity. Sentences with similar meaning stay together.

```csharp
public class SemanticChunkingStrategy : IChunkingStrategy
{
    public async Task<IReadOnlyList<TextChunk>> ChunkAsync(
        string text, ChunkingConfiguration config, CancellationToken ct)
    {
        // 1. Split into sentences using NLP
        var sentences = SplitIntoSentences(text);
        
        // 2. Embed all sentences
        var embeddings = await _embeddingProvider.GenerateBatchAsync(sentences, ct);
        
        // 3. Compute cosine similarity between consecutive sentences
        var similarities = ComputeConsecutiveSimilarities(embeddings);
        
        // 4. Find breakpoints where similarity drops below threshold
        var breakpoints = FindBreakpoints(similarities, threshold: 0.75f);
        
        // 5. Group sentences into chunks at breakpoints
        return GroupIntoBoundedChunks(sentences, breakpoints, config.ChunkSize);
    }
}
```

**Best for**: Scientific papers, narrative documents, Q&A datasets

### Chunking Configuration Per Knowledge Base

```csharp
public record ChunkingConfiguration
{
    public ChunkingStrategyType Strategy { get; init; } = ChunkingStrategyType.Recursive;
    public int ChunkSize { get; init; } = 512;          // tokens
    public int ChunkOverlap { get; init; } = 64;        // tokens
    public string[] Separators { get; init; } = [];      // custom separators
    public bool PreserveHeadings { get; init; } = true;  // keep headings with following text
    public bool SplitCodeBlocks { get; init; } = false;  // keep code blocks intact
    public int MinChunkSize { get; init; } = 50;         // discard tiny chunks
}
```

### Chunk Metadata Enrichment

Each chunk is enriched with contextual metadata:

```csharp
public record TextChunk
{
    public int SequenceIndex { get; init; }
    public string Content { get; init; } = "";
    public int TokenCount { get; init; }
    public int[]? PageNumbers { get; init; }      // For PDF source mapping
    public string? HeadingContext { get; init; }  // Parent heading for context
    public string? PreviousChunkPreview { get; init; }  // Optional: contextual overlap
    public Dictionary<string, string> Metadata { get; init; } = new();
}
```

---

## 3. Embedding Strategy

### Provider Abstraction

```csharp
public interface IEmbeddingProvider
{
    string ProviderName { get; }
    string ModelName { get; }
    int Dimensions { get; }

    Task<float[]> GenerateAsync(string text, CancellationToken ct);
    Task<IReadOnlyList<float[]>> GenerateBatchAsync(
        IReadOnlyList<string> texts, 
        CancellationToken ct);
}

public class OpenAIEmbeddingProvider : IEmbeddingProvider
{
    private const int MaxBatchSize = 100;
    private const int MaxTokensPerBatch = 300_000; // OpenAI limit

    public async Task<IReadOnlyList<float[]>> GenerateBatchAsync(
        IReadOnlyList<string> texts, CancellationToken ct)
    {
        // Batch into groups of MaxBatchSize
        // Retry with exponential backoff on rate limit (429)
        // Track token usage for cost monitoring
    }
}
```

### Supported Embedding Models

| Provider | Model | Dimensions | Max Input | Cost |
|----------|-------|-----------|-----------|------|
| OpenAI | text-embedding-3-small | 1536 | 8,191 tokens | $0.02/1M tokens |
| OpenAI | text-embedding-3-large | 3072 | 8,191 tokens | $0.13/1M tokens |
| Ollama | nomic-embed-text | 768 | 8,192 tokens | Free (local) |
| Ollama | mxbai-embed-large | 1024 | 512 tokens | Free (local) |

### Embedding Quality Optimization

```csharp
// Add task-specific prefix for better retrieval quality
// (OpenAI recommends this for asymmetric retrieval tasks)

public static string PrepareForIndexing(string text) =>
    $"Represent this document for retrieval: {text}";

public static string PrepareForQuery(string text) =>
    $"Search for documents that answer: {text}";
```

### Batch Processing with Rate Limiting

```csharp
public class EmbeddingBatchProcessor
{
    private readonly SemaphoreSlim _rateLimitSemaphore = new(10); // max concurrent requests
    private readonly RateLimiter _tokenRateLimiter; // token-per-minute limiter

    public async Task ProcessCollectionAsync(ChunkCollection collection, CancellationToken ct)
    {
        var batches = collection.Chunks
            .Where(c => c.EmbeddingStatus == EmbeddingStatus.NotGenerated)
            .Chunk(50) // 50 chunks per API call
            .ToList();

        await Parallel.ForEachAsync(batches, new ParallelOptions
        {
            MaxDegreeOfParallelism = 5,
            CancellationToken = ct
        }, async (batch, batchCt) =>
        {
            await _rateLimitSemaphore.WaitAsync(batchCt);
            try
            {
                var texts = batch.Select(c => c.Content).ToList();
                var embeddings = await _provider.GenerateBatchAsync(texts, batchCt);
                await _repository.UpdateEmbeddingsAsync(batch, embeddings, batchCt);
            }
            finally
            {
                _rateLimitSemaphore.Release();
            }
        });
    }
}
```

---

## 4. Retrieval Pipeline

### Standard Retrieval

```csharp
public class RetrievalService : IRetrievalService
{
    public async Task<RetrievalResult> RetrieveAsync(
        RetrievalRequest request, 
        CancellationToken ct)
    {
        // 1. Generate query embedding
        var queryEmbedding = await _embeddingProvider.GenerateAsync(
            PrepareForQuery(request.Query), ct);

        // 2. Execute vector search
        var searchHits = await _chunkRepository.VectorSearchAsync(
            queryEmbedding,
            request.KnowledgeBaseId,
            topK: request.TopK * 2,   // oversample for re-ranking
            minScore: 0.60f,
            ct);

        // 3. Optional: Re-rank with cross-encoder
        var rerankedHits = request.UseReranking
            ? await _reranker.RerankAsync(request.Query, searchHits, ct)
            : searchHits;

        // 4. Return top-K after re-ranking
        return new RetrievalResult
        {
            Hits = rerankedHits.Take(request.TopK).ToList(),
            TotalCandidates = searchHits.Count,
            QueryEmbeddingTokens = CountTokens(request.Query)
        };
    }
}
```

### Advanced: HyDE (Hypothetical Document Embeddings)

```csharp
// Generate a hypothetical document that would answer the query,
// then use THAT document's embedding for retrieval.
// Improves retrieval for questions that don't match document phrasing.

public class HyDERetrievalStrategy
{
    public async Task<float[]> GenerateHyDEEmbeddingAsync(string query, CancellationToken ct)
    {
        // Step 1: Ask LLM to generate a hypothetical answer
        var hypotheticalAnswer = await _llmProvider.GenerateAsync(
            $"Write a detailed paragraph that would answer this question: {query}",
            new ModelConfiguration { Temperature = 0.7f, MaxTokens = 300 },
            ct);

        // Step 2: Embed the hypothetical answer (not the query)
        return await _embeddingProvider.GenerateAsync(hypotheticalAnswer.Content, ct);
    }
}
```

### Query Expansion

```csharp
// Expand a single query into multiple semantically related queries
// Run multiple retrievals and merge/deduplicate results

public class QueryExpansionStrategy
{
    public async Task<RetrievalResult> RetrieveWithExpansionAsync(
        string query, RetrievalConfig config, CancellationToken ct)
    {
        var expandedQueries = await _llmProvider.GenerateAsync(
            $"Generate 3 alternative phrasings of: '{query}'. Return as JSON array.",
            config.ExpansionModel, ct);

        var allQueries = new[] { query }.Concat(ParseJsonArray(expandedQueries.Content));

        var allResults = await Task.WhenAll(
            allQueries.Select(q => _baseRetrieval.RetrieveAsync(q, config, ct)));

        return MergeAndDeduplicateResults(allResults, query);
    }
}
```

---

## 5. Prompt Orchestration

### System Prompt Templates

```csharp
// Default RAG System Prompt
public static class SystemPrompts
{
    public const string RagDefault = """
        You are a knowledgeable AI assistant with access to a curated knowledge base.
        
        INSTRUCTIONS:
        - Answer questions based ONLY on the provided context sections below
        - If the answer cannot be found in the context, explicitly say "I don't have information about that in the current knowledge base"
        - Always cite your sources by referencing the document name and section
        - Be concise but complete in your answers
        - Do not make up information not present in the context
        - If asked about something outside the context, acknowledge the limitation
        
        CONTEXT:
        {context}
        """;

    public const string ConversationalRag = """
        You are a helpful AI assistant with memory of our conversation and access to relevant documents.
        
        Use the retrieved context to answer questions accurately.
        Refer to previous conversation turns when relevant.
        
        RETRIEVED CONTEXT:
        {context}
        
        CONVERSATION HISTORY:
        {chat_history}
        """;
}
```

### Prompt Construction Pipeline

```csharp
public class ContextAssemblyService : IContextAssemblyService
{
    public async Task<AssembledPrompt> AssembleAsync(
        AssemblyRequest request, 
        CancellationToken ct)
    {
        var budget = new TokenBudget(request.MaxContextTokens);

        // 1. Reserve tokens for completion
        budget.Reserve("completion", request.MaxCompletionTokens);

        // 2. Allocate system prompt
        var systemPrompt = await _promptRenderer.RenderAsync(
            request.SystemPromptTemplateId, request.Variables, ct);
        budget.Allocate("system", CountTokens(systemPrompt));

        // 3. Allocate user query
        budget.Allocate("query", CountTokens(request.Query));

        // 4. Allocate conversation history (most recent messages first)
        var historyBudget = budget.Remaining * 0.3; // 30% of remaining for history
        var history = TrimHistoryToTokenBudget(request.ConversationHistory, (int)historyBudget);
        budget.Allocate("history", CountTokens(SerializeHistory(history)));

        // 5. Fill remaining budget with retrieved context
        var contextBudget = budget.Remaining;
        var contextChunks = SelectChunksForBudget(request.RetrievalResult.Hits, (int)contextBudget);

        return new AssembledPrompt
        {
            SystemContent = systemPrompt,
            UserContent = FormatUserMessage(request.Query, contextChunks, history),
            SelectedChunks = contextChunks,
            TokenBreakdown = budget.GetBreakdown()
        };
    }

    private string FormatUserMessage(
        string query, 
        IReadOnlyList<SearchHit> chunks, 
        IReadOnlyList<Message> history)
    {
        var sb = new StringBuilder();

        if (chunks.Count > 0)
        {
            sb.AppendLine("CONTEXT:");
            for (int i = 0; i < chunks.Count; i++)
            {
                sb.AppendLine($"[Source {i + 1}: {chunks[i].DocumentName}]");
                sb.AppendLine(chunks[i].Content);
                sb.AppendLine();
            }
        }

        if (history.Count > 0)
        {
            sb.AppendLine("PREVIOUS CONVERSATION:");
            foreach (var msg in history)
                sb.AppendLine($"{msg.Role}: {msg.Content}");
            sb.AppendLine();
        }

        sb.AppendLine($"QUESTION: {query}");

        return sb.ToString();
    }
}
```

---

## 6. Context Management

### Token Budget Management

```csharp
public class TokenBudget
{
    private readonly int _totalBudget;
    private readonly Dictionary<string, int> _allocations = new();

    public TokenBudget(int totalBudget) => _totalBudget = totalBudget;

    public int Remaining => _totalBudget - _allocations.Values.Sum();
    public bool CanAllocate(string key, int tokens) => Remaining >= tokens;

    public void Reserve(string key, int tokens) =>
        _allocations[key] = tokens;

    public void Allocate(string key, int tokens)
    {
        if (tokens > Remaining)
            throw new TokenBudgetExceededException(key, tokens, Remaining);
        _allocations[key] = tokens;
    }
}
```

### Conversation Memory Management

```csharp
public class ConversationMemoryManager
{
    // Sliding window: keep N most recent message pairs
    public IReadOnlyList<Message> GetWindowedHistory(
        IReadOnlyList<Message> allMessages, 
        MemoryConfig config)
    {
        return allMessages
            .Where(m => m.Role != MessageRole.System)
            .TakeLast(config.WindowSize * 2) // *2 for user+assistant pairs
            .ToList();
    }

    // Summary compression: summarize old messages when window is full
    public async Task<string?> GetSummarizedHistoryAsync(
        IReadOnlyList<Message> messages,
        MemoryConfig config,
        CancellationToken ct)
    {
        if (!config.SummaryEnabled || messages.Count < config.WindowSize)
            return null;

        var olderMessages = messages.SkipLast(config.WindowSize * 2);
        var summaryPrompt = $"Summarize this conversation in 3-5 sentences:\n{SerializeMessages(olderMessages)}";

        var summary = await _llmProvider.GenerateAsync(summaryPrompt, 
            new ModelConfiguration { MaxTokens = 300 }, ct);
        
        return $"[Previous conversation summary: {summary.Content}]";
    }
}
```

---

## 7. Semantic Caching

### Cache Architecture

```
Query
  │
  ▼
Generate Query Embedding
  │
  ▼
Redis: Lookup similar embeddings in cache index (HNSW in Redis)
  │
  ├── Similarity >= 0.92? ─── YES ──▶ Return cached response (< 20ms)
  │
  └── NO
      │
      ▼
Execute full RAG pipeline
      │
      ▼
Store in cache:
  - Cache key: hash(knowledgeBaseId + queryEmbedding)
  - Cache value: {response, citations, tokenUsage, cachedAt}
  - Cache index: sorted set with embedding → key mapping
  - TTL: 24 hours (configurable per workspace)
```

### Cache Key Design

```csharp
public static string ComputeCacheKey(
    Guid knowledgeBaseId,
    float[] queryEmbedding,
    ModelConfiguration modelConfig)
{
    // Cache is scoped to: KB + model configuration
    // Different models or temperatures produce different responses
    var configHash = ComputeConfigHash(modelConfig);
    var embeddingHash = ComputeEmbeddingHash(queryEmbedding);
    return $"nexusai:semantic-cache:{knowledgeBaseId}:{configHash}:{embeddingHash}";
}
```

### Cache Miss Handling

```csharp
public class SemanticCacheDecorator : ILlmOrchestrator
{
    public async Task<LlmResponse> ExecuteAsync(PipelineRequest request, CancellationToken ct)
    {
        // 1. Try cache
        var cached = await _cache.TryGetAsync(request.Query, request.KnowledgeBaseId, ct);
        if (cached is not null)
        {
            _metrics.IncrementCacheHit();
            return cached.ToLlmResponse(isCached: true);
        }

        // 2. Execute pipeline
        _metrics.IncrementCacheMiss();
        var response = await _inner.ExecuteAsync(request, ct);

        // 3. Cache result (fire-and-forget, don't block response)
        _ = _cache.StoreAsync(request.Query, request.KnowledgeBaseId, response, ct);

        return response;
    }
}
```

---

## 8. LLM Provider Abstraction

### Provider Interface

```csharp
public interface ILlmProvider
{
    string ProviderName { get; }
    bool SupportsStreaming { get; }
    bool SupportsFunctionCalling { get; }

    Task<LlmResponse> CompleteAsync(
        LlmRequest request, 
        CancellationToken ct);

    IAsyncEnumerable<LlmStreamChunk> StreamAsync(
        LlmRequest request, 
        CancellationToken ct);

    Task<bool> IsHealthyAsync(CancellationToken ct);
}

public record LlmRequest
{
    public IReadOnlyList<LlmMessage> Messages { get; init; } = [];
    public string ModelName { get; init; } = "";
    public float Temperature { get; init; } = 0.7f;
    public int MaxTokens { get; init; } = 2048;
    public float TopP { get; init; } = 1.0f;
    public IReadOnlyList<LlmTool>? Tools { get; init; }
    public string? ResponseFormat { get; init; } // "json_object" | null
}

public record LlmResponse
{
    public string Content { get; init; } = "";
    public string FinishReason { get; init; } = "";
    public TokenUsage Usage { get; init; } = new();
    public string ModelUsed { get; init; } = "";
    public TimeSpan Latency { get; init; }
    public IReadOnlyList<LlmToolCall>? ToolCalls { get; init; }
}
```

### Provider Implementations

```csharp
// OpenAI Provider
public class OpenAILlmProvider : ILlmProvider
{
    public string ProviderName => "openai";

    public async IAsyncEnumerable<LlmStreamChunk> StreamAsync(
        LlmRequest request, 
        [EnumeratorCancellation] CancellationToken ct)
    {
        var openAiRequest = MapToOpenAIRequest(request);
        
        await foreach (var chunk in _client.Chat.CompletionsStreamingAsync(openAiRequest, ct))
        {
            if (chunk.Choices?.FirstOrDefault()?.Delta?.Content is string content)
            {
                yield return new LlmStreamChunk
                {
                    Delta = content,
                    IsFinal = false
                };
            }
        }

        yield return new LlmStreamChunk { Delta = "", IsFinal = true };
    }
}

// Ollama Provider
public class OllamaLlmProvider : ILlmProvider
{
    public string ProviderName => "ollama";

    public async IAsyncEnumerable<LlmStreamChunk> StreamAsync(
        LlmRequest request,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/chat")
        {
            Content = JsonContent.Create(MapToOllamaRequest(request))
        };

        var response = await _httpClient.SendAsync(httpRequest, 
            HttpCompletionOption.ResponseHeadersRead, ct);

        await foreach (var line in ReadNdjsonStreamAsync(response, ct))
        {
            var chunk = JsonSerializer.Deserialize<OllamaStreamChunk>(line);
            yield return new LlmStreamChunk
            {
                Delta = chunk?.Message?.Content ?? "",
                IsFinal = chunk?.Done ?? false
            };
        }
    }
}
```

### Provider Router

```csharp
public class ProviderRouter : IProviderRouter
{
    public async Task<ILlmProvider> SelectProviderAsync(
        ProviderRoutingRequest request, 
        CancellationToken ct)
    {
        // Strategy 1: Explicit provider specified
        if (request.ExplicitProvider is not null)
            return GetProvider(request.ExplicitProvider);

        // Strategy 2: Capability-based routing
        if (request.RequiresFunctionCalling)
            return GetCapableProvider(p => p.SupportsFunctionCalling);

        // Strategy 3: Cost-optimized routing
        if (request.CostOptimized)
            return await GetCheapestHealthyProviderAsync(ct);

        // Strategy 4: Failover routing
        foreach (var provider in _providers.OrderBy(p => p.Priority))
        {
            if (await provider.IsHealthyAsync(ct))
                return provider;
        }

        throw new NoAvailableProviderException();
    }
}
```

---

## 9. Advanced RAG Patterns

### Self-RAG (Self-Reflective RAG)

```csharp
// The LLM decides whether retrieval is needed and critiques its own response

public class SelfRagPipeline
{
    public async Task<LlmResponse> ExecuteAsync(string query, CancellationToken ct)
    {
        // Step 1: Decide if retrieval is needed
        var retrievalDecision = await _llm.CompleteAsync(
            BuildRetrievalDecisionPrompt(query), ct);

        if (!NeedsRetrieval(retrievalDecision))
        {
            // Answer from parametric knowledge only
            return await _llm.CompleteAsync(BuildDirectAnswerPrompt(query), ct);
        }

        // Step 2: Retrieve
        var chunks = await _retrieval.RetrieveAsync(query, ct);

        // Step 3: Generate with context
        var response = await _llm.CompleteAsync(BuildRagPrompt(query, chunks), ct);

        // Step 4: Critique — is the response grounded?
        var critique = await _llm.CompleteAsync(
            BuildGroundednessCheckPrompt(query, chunks, response.Content), ct);

        if (!IsGrounded(critique))
        {
            // Regenerate with stronger grounding instruction
            return await _llm.CompleteAsync(BuildStrictRagPrompt(query, chunks), ct);
        }

        return response;
    }
}
```

### Contextual Compression

```csharp
// Instead of passing full chunks, extract only the relevant sentences

public class ContextualCompressionRetriever
{
    public async Task<IReadOnlyList<CompressedChunk>> RetrieveAndCompressAsync(
        string query, 
        IReadOnlyList<SearchHit> rawChunks, 
        CancellationToken ct)
    {
        return await Task.WhenAll(rawChunks.Select(async chunk =>
        {
            var prompt = $"""
                Given the question: "{query}"
                Extract only the sentences from the following text that are relevant to answering it.
                If no sentences are relevant, return "NOT_RELEVANT".
                
                Text: {chunk.Content}
                
                Relevant sentences:
                """;

            var compressed = await _llm.CompleteAsync(prompt, ct);

            return compressed.Content == "NOT_RELEVANT" 
                ? null 
                : new CompressedChunk(chunk, compressed.Content);
        }))
        .ContinueWith(t => t.Result.Where(c => c is not null).ToList()!);
    }
}
```

### RAG Evaluation with RAGAS Metrics

```csharp
public class RagEvaluationService
{
    // Faithfulness: Does the answer only contain info from the context?
    // Answer Relevancy: Is the answer relevant to the question?
    // Context Precision: Is the retrieved context actually relevant?
    // Context Recall: Was all relevant information retrieved?

    public async Task<RagEvaluationResult> EvaluateAsync(
        string query,
        string answer,
        IReadOnlyList<string> contexts,
        string? groundTruth,
        CancellationToken ct)
    {
        var faithfulness = await MeasureFaithfulnessAsync(answer, contexts, ct);
        var answerRelevancy = await MeasureAnswerRelevancyAsync(query, answer, ct);
        var contextPrecision = await MeasureContextPrecisionAsync(query, contexts, ct);

        return new RagEvaluationResult
        {
            Faithfulness = faithfulness,
            AnswerRelevancy = answerRelevancy,
            ContextPrecision = contextPrecision,
            OverallScore = (faithfulness + answerRelevancy + contextPrecision) / 3
        };
    }
}
```
