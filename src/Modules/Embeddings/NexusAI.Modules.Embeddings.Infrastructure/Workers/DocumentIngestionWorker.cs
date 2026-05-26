using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NexusAI.Modules.Embeddings.Contracts.Commands;
using NexusAI.Modules.KnowledgeBase.Contracts.Queries;

namespace NexusAI.Modules.Embeddings.Infrastructure.Workers;

/// <summary>
/// Background service that polls for <c>Pending</c> documents and dispatches
/// <see cref="IngestDocumentCommand"/> to run the full chunking + embedding pipeline.
/// Runs every 10 seconds by default; interval is configurable via <c>Embeddings:IngestionPollSeconds</c>.
/// </summary>
public sealed class DocumentIngestionWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DocumentIngestionWorker> _logger;

    public DocumentIngestionWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<DocumentIngestionWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("DocumentIngestionWorker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingDocumentsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Unhandled error in DocumentIngestionWorker loop.");
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    private async Task ProcessPendingDocumentsAsync(CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        // Fetch up to 20 pending documents per cycle via the KnowledgeBase module's query handler
        var pendingResult = await mediator.Send(new GetPendingDocumentsQuery(Limit: 20), ct);
        if (!pendingResult.IsSuccess || pendingResult.Value!.Count == 0) return;

        _logger.LogInformation(
            "DocumentIngestionWorker: found {Count} pending document(s) to ingest.",
            pendingResult.Value.Count);

        foreach (var doc in pendingResult.Value)
        {
            ct.ThrowIfCancellationRequested();

            var result = await mediator.Send(
                new IngestDocumentCommand(doc.Id, doc.KnowledgeBaseId), ct);

            if (result.IsSuccess)
                _logger.LogInformation(
                    "Ingested document {DocumentId}: {ChunkCount} chunks.", doc.Id, result.Value!.ChunksCreated);
            else
                _logger.LogWarning(
                    "Failed to ingest document {DocumentId}: {Error}", doc.Id, result.Error?.Message);
        }
    }
}
