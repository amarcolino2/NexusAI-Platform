using MongoDB.Driver;
using NexusAI.Modules.Embeddings.Domain.Entities;
using NexusAI.Modules.Embeddings.Domain.Repositories;
using NexusAI.Modules.Embeddings.Infrastructure.Persistence;

namespace NexusAI.Modules.Embeddings.Infrastructure.Repositories;

public sealed class ChunkRepository : IChunkRepository
{
    private readonly IMongoCollection<ChunkDocument> _col;

    public ChunkRepository(EmbeddingsDbContext ctx) => _col = ctx.Chunks;

    public async Task AddManyAsync(IEnumerable<EmbeddingChunk> chunks, CancellationToken ct = default)
    {
        var docs = chunks.Select(c => new ChunkDocument
        {
            Id = c.Id.ToString(),
            DocumentId = c.DocumentId.ToString(),
            KnowledgeBaseId = c.KnowledgeBaseId.ToString(),
            Text = c.Text,
            ChunkIndex = c.ChunkIndex,
            Embedding = c.Embedding,
            TokenCount = c.TokenCount,
            CreatedAt = c.CreatedAt
        }).ToList();

        if (docs.Count > 0)
            await _col.InsertManyAsync(docs, cancellationToken: ct);
    }

    public async Task DeleteByDocumentAsync(Guid documentId, CancellationToken ct = default)
        => await _col.DeleteManyAsync(c => c.DocumentId == documentId.ToString(), ct);

    public async Task<IReadOnlyList<EmbeddingChunk>> SearchSimilarAsync(
        Guid knowledgeBaseId,
        float[] queryVector,
        int topK,
        double minScore,
        CancellationToken ct = default)
    {
        // Atlas Vector Search pipeline — requires a vector search index named "embedding_vector_index"
        var pipeline = new[]
        {
            new MongoDB.Bson.BsonDocument("$vectorSearch", new MongoDB.Bson.BsonDocument
            {
                { "index", "embedding_vector_index" },
                { "path", "Embedding" },
                { "queryVector", new MongoDB.Bson.BsonArray(queryVector.Select(f => (object)(double)f)) },
                { "numCandidates", topK * 10 },
                { "limit", topK },
                { "filter", new MongoDB.Bson.BsonDocument("KnowledgeBaseId", knowledgeBaseId.ToString()) }
            }),
            // Project vectorSearchScore into a dedicated field
            new MongoDB.Bson.BsonDocument("$addFields", new MongoDB.Bson.BsonDocument
            {
                { "VectorScore", new MongoDB.Bson.BsonDocument("$meta", "vectorSearchScore") }
            }),
            new MongoDB.Bson.BsonDocument("$match", new MongoDB.Bson.BsonDocument
            {
                { "VectorScore", new MongoDB.Bson.BsonDocument("$gte", minScore) }
            })
        };

        var results = await _col.Aggregate<ChunkDocumentWithScore>(pipeline, cancellationToken: ct).ToListAsync(ct);

        return results.Select(r =>
        {
            var chunk = (EmbeddingChunk)System.Runtime.CompilerServices.RuntimeHelpers
                .GetUninitializedObject(typeof(EmbeddingChunk));
            typeof(EmbeddingChunk).GetProperty("Id")!.SetValue(chunk, Guid.Parse(r.Id));
            typeof(EmbeddingChunk).GetProperty("DocumentId")!.SetValue(chunk, Guid.Parse(r.DocumentId));
            typeof(EmbeddingChunk).GetProperty("KnowledgeBaseId")!.SetValue(chunk, Guid.Parse(r.KnowledgeBaseId));
            typeof(EmbeddingChunk).GetProperty("Text")!.SetValue(chunk, r.Text);
            typeof(EmbeddingChunk).GetProperty("ChunkIndex")!.SetValue(chunk, r.ChunkIndex);
            typeof(EmbeddingChunk).GetProperty("Embedding")!.SetValue(chunk, r.Embedding);
            typeof(EmbeddingChunk).GetProperty("Score")!.SetValue(chunk, r.VectorScore);
            return chunk;
        }).ToList();
    }
}
