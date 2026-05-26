using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NexusAI.SharedKernel.Application;
using NexusAI.SharedKernel.Observability;
using NexusAI.Modules.Embeddings.Contracts.Commands;
using NexusAI.Modules.Embeddings.Contracts.DTOs;
using NexusAI.Modules.Embeddings.Domain.Entities;
using NexusAI.Modules.Embeddings.Domain.Repositories;
using NexusAI.Modules.Embeddings.Application.Services;
using NexusAI.Modules.KnowledgeBase.Contracts.Queries;
using NexusAI.Modules.KnowledgeBase.Contracts.Commands;

namespace NexusAI.Modules.Embeddings.Application.Commands;

public sealed class IngestDocumentCommandHandler
    : IRequestHandler<IngestDocumentCommand, Result<IngestResultDto>>
{
    private static readonly ActivitySource _activitySource = new("NexusAI.Embeddings");

    private readonly IEmbeddingProvider _embeddingProvider;
    private readonly ITextChunker _chunker;
    private readonly IChunkRepository _chunkRepo;
    private readonly IMediator _mediator;
    private readonly IConfiguration _config;
    private readonly IDocumentFileReader _fileReader;
    private readonly IEnumerable<ITextExtractor> _extractors;
    private readonly ILogger<IngestDocumentCommandHandler> _logger;

    public IngestDocumentCommandHandler(
        IEmbeddingProvider embeddingProvider,
        ITextChunker chunker,
        IChunkRepository chunkRepo,
        IMediator mediator,
        IConfiguration config,
        IDocumentFileReader fileReader,
        IEnumerable<ITextExtractor> extractors,
        ILogger<IngestDocumentCommandHandler> logger)
    {
        _embeddingProvider = embeddingProvider;
        _chunker = chunker;
        _chunkRepo = chunkRepo;
        _mediator = mediator;
        _config = config;
        _fileReader = fileReader;
        _extractors = extractors;
        _logger = logger;
    }

    public async Task<Result<IngestResultDto>> Handle(
        IngestDocumentCommand request,
        CancellationToken cancellationToken)
    {
        using var activity = _activitySource.StartActivity("IngestDocument");
        activity?.SetTag("document.id", request.DocumentId);
        activity?.SetTag("kb.id", request.KnowledgeBaseId);

        var sw = Stopwatch.StartNew();

        // ── Step 1: Fetch document metadata ─────────────────────────────────
        var docResult = await _mediator.Send(
            new GetDocumentByIdQuery(request.DocumentId), cancellationToken);

        if (!docResult.IsSuccess)
            return Result.Failure<IngestResultDto>(docResult.Error);

        var doc = docResult.Value!;

        // ── Step 2: Mark as Processing ──────────────────────────────────────
        await _mediator.Send(
            new MarkDocumentProcessingCommand(request.DocumentId), cancellationToken);

        try
        {
            // ── Step 3: Read raw bytes from storage ──────────────────────────
            await using var fileStream = await _fileReader.OpenReadAsync(doc.StoragePath, cancellationToken);

            // ── Step 4: Extract text using the appropriate extractor ─────────
            var extractor = _extractors.FirstOrDefault(e => e.CanHandle(doc.ContentType))
                ?? throw new NotSupportedException($"No text extractor found for content type '{doc.ContentType}'.");

            var documentText = await extractor.ExtractAsync(fileStream, doc.ContentType, cancellationToken);

            if (string.IsNullOrWhiteSpace(documentText))
            {
                _logger.LogWarning("Document {DocumentId} produced empty text; marking as failed.", request.DocumentId);
                await _mediator.Send(new MarkDocumentFailedCommand(request.DocumentId, "Extracted text is empty."), cancellationToken);
                return Result.Failure<IngestResultDto>(new Error("EMPTY_DOCUMENT", "Document produced no extractable text.", ErrorType.Validation));
            }

            // ── Step 5: Chunk ────────────────────────────────────────────────
            var chunkSize = int.Parse(_config["Embeddings:ChunkSize"] ?? "512");
            var overlap   = int.Parse(_config["Embeddings:ChunkOverlap"] ?? "50");
            var textChunks = _chunker.Chunk(documentText, chunkSize, overlap);

            // ── Step 6: Delete any pre-existing chunks for this document ─────
            await _chunkRepo.DeleteByDocumentAsync(request.DocumentId, cancellationToken);

            // ── Step 7: Generate embeddings in parallel batches ──────────────
            const int batchSize = 20;
            var allChunks = new List<EmbeddingChunk>(textChunks.Count);

            for (int i = 0; i < textChunks.Count; i += batchSize)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var batch = textChunks.Skip(i).Take(batchSize).ToList();
                var embeddings = await _embeddingProvider.GenerateBatchEmbeddingsAsync(batch, cancellationToken);

                for (int j = 0; j < batch.Count; j++)
                {
                    allChunks.Add(EmbeddingChunk.Create(
                        request.DocumentId,
                        request.KnowledgeBaseId,
                        batch[j],
                        i + j,
                        embeddings[j]));
                }
            }

            // ── Step 8: Persist chunks ───────────────────────────────────────
            await _chunkRepo.AddManyAsync(allChunks, cancellationToken);

            // ── Step 9: Mark document as Processed ──────────────────────────
            await _mediator.Send(
                new MarkDocumentProcessedCommand(request.DocumentId, allChunks.Count), cancellationToken);

            NexusAIMetrics.EmbeddingsGeneratedTotal.Add(allChunks.Count);
            NexusAIMetrics.DocumentsIngestedTotal.Add(1);
            sw.Stop();

            _logger.LogInformation(
                "Document {DocumentId} ingested: {ChunkCount} chunks in {Elapsed:F1}s.",
                request.DocumentId, allChunks.Count, sw.Elapsed.TotalSeconds);

            return Result.Success(new IngestResultDto(request.DocumentId, allChunks.Count, sw.Elapsed));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to ingest document {DocumentId}.", request.DocumentId);
            await _mediator.Send(new MarkDocumentFailedCommand(request.DocumentId, ex.Message), cancellationToken);
            return Result.Failure<IngestResultDto>(new Error("INGESTION_FAILED", ex.Message, ErrorType.Internal));
        }
    }
}
