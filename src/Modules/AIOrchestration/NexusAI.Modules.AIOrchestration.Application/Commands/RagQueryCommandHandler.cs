using System.Diagnostics;
using System.Text;
using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.SharedKernel.Observability;
using NexusAI.Modules.AIOrchestration.Contracts.Commands;
using NexusAI.Modules.AIOrchestration.Contracts.DTOs;
using NexusAI.Modules.AIOrchestration.Application.Services;
using NexusAI.Modules.Embeddings.Contracts.Queries;
using NexusAI.Modules.Embeddings.Contracts.DTOs;

namespace NexusAI.Modules.AIOrchestration.Application.Commands;

public sealed class RagQueryCommandHandler : IRequestHandler<RagQueryCommand, Result<RagResponseDto>>
{
    private static readonly ActivitySource _activitySource = new("NexusAI.AIOrchestration");

    private readonly ILlmProvider _llmProvider;
    private readonly ISemanticCacheService _cache;
    private readonly IMediator _mediator;

    public RagQueryCommandHandler(
        ILlmProvider llmProvider,
        ISemanticCacheService cache,
        IMediator mediator)
    {
        _llmProvider = llmProvider;
        _cache = cache;
        _mediator = mediator;
    }

    public async Task<Result<RagResponseDto>> Handle(
        RagQueryCommand request,
        CancellationToken cancellationToken)
    {
        using var activity = _activitySource.StartActivity("RagPipeline");
        activity?.SetTag("kb.id", request.KnowledgeBaseId);
        var sw = Stopwatch.StartNew();

        // ── Step 1: Generate query embedding ────────────────────────────────
        var embeddingResult = await _mediator.Send(
            new GenerateEmbeddingQuery(request.Query), cancellationToken);

        if (!embeddingResult.IsSuccess)
            return Result.Failure<RagResponseDto>(embeddingResult.Error!);

        var queryEmbedding = embeddingResult.Value!;

        // ── Step 2: Check semantic cache (uses real embedding for future vector-sim cache) ──
        var cachedResponse = await _cache.GetAsync(request.Query, queryEmbedding, cancellationToken);
        if (cachedResponse is not null)
        {
            NexusAIMetrics.CacheHitsTotal.Add(1);
            sw.Stop();
            return Result.Success(new RagResponseDto(
                cachedResponse, Array.Empty<SourceReferenceDto>(),
                _llmProvider.ProviderName, 0, 0, true, sw.Elapsed));
        }

        NexusAIMetrics.CacheMissesTotal.Add(1);

        // ── Step 3: Atlas Vector Search with real query embedding ────────────
        var chunksResult = await _mediator.Send(
            new SearchSimilarChunksQuery(request.KnowledgeBaseId, queryEmbedding, TopK: 5), cancellationToken);

        var chunks = chunksResult.IsSuccess
            ? chunksResult.Value!
            : Array.Empty<SimilarChunkDto>();

        // ── Step 4: Build system prompt + context ───────────────────────────
        var systemPrompt = request.SystemPrompt
            ?? "You are a helpful AI assistant. Answer questions based only on the provided context. "
             + "If the context does not contain enough information to answer, say so clearly.";

        var contextBuilder = new StringBuilder();
        if (chunks.Count > 0)
        {
            contextBuilder.AppendLine("## Relevant Context");
            for (int i = 0; i < chunks.Count; i++)
                contextBuilder.AppendLine($"[Source {i + 1}] (score: {chunks[i].Score:F3}): {chunks[i].Text}");
            contextBuilder.AppendLine();
        }

        // ── Step 5: Incorporate conversation history ─────────────────────────
        var messageBuilder = new StringBuilder();
        if (request.History is { Count: > 0 })
        {
            messageBuilder.AppendLine("## Conversation History");
            foreach (var turn in request.History)
                messageBuilder.AppendLine($"{turn.Role}: {turn.Content}");
            messageBuilder.AppendLine();
        }

        contextBuilder.Append(messageBuilder);
        contextBuilder.AppendLine("## Question");
        contextBuilder.Append(request.Query);

        // ── Step 6: LLM completion ───────────────────────────────────────────
        var llmResponse = await _llmProvider.CompleteAsync(
            new LlmRequest(systemPrompt, contextBuilder.ToString(), request.MaxTokens, request.Temperature),
            cancellationToken);

        NexusAIMetrics.LlmTokensUsedTotal.Add(llmResponse.PromptTokens + llmResponse.CompletionTokens);
        NexusAIMetrics.RagQueriesTotal.Add(1);
        sw.Stop();
        NexusAIMetrics.RagLatencyMs.Record(sw.Elapsed.TotalMilliseconds);

        // ── Step 7: Store result in cache ────────────────────────────────────
        await _cache.SetAsync(request.Query, queryEmbedding, llmResponse.Content, cancellationToken);

        var sources = chunks
            .Select(c => new SourceReferenceDto(c.ChunkId, c.DocumentId, c.Text, c.Score))
            .ToList();

        return Result.Success(new RagResponseDto(
            llmResponse.Content, sources, llmResponse.Provider,
            llmResponse.PromptTokens, llmResponse.CompletionTokens, false, sw.Elapsed));
    }
}
