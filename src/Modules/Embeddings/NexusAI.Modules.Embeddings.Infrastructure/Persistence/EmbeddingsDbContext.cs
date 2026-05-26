using MongoDB.Driver;
using Microsoft.Extensions.Configuration;

namespace NexusAI.Modules.Embeddings.Infrastructure.Persistence;

public sealed class EmbeddingsDbContext
{
    private readonly IMongoDatabase _db;

    public EmbeddingsDbContext(IConfiguration configuration)
    {
        var cs = configuration.GetConnectionString("MongoDB") ?? "mongodb://localhost:27017";
        var dbName = configuration["MongoDB:DatabaseName"] ?? "nexusai";
        _db = new MongoClient(cs).GetDatabase(dbName);
    }

    public IMongoCollection<ChunkDocument> Chunks =>
        _db.GetCollection<ChunkDocument>("emb_chunks");
}

public sealed class ChunkDocument
{
    [MongoDB.Bson.Serialization.Attributes.BsonId]
    public string Id { get; set; } = string.Empty;
    public string DocumentId { get; set; } = string.Empty;
    public string KnowledgeBaseId { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public int ChunkIndex { get; set; }
    public float[] Embedding { get; set; } = Array.Empty<float>();
    public int TokenCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Extends <see cref="ChunkDocument"/> with the <c>$meta: vectorSearchScore</c> field projected by the Atlas pipeline.</summary>
public sealed class ChunkDocumentWithScore : ChunkDocument
{
    public double VectorScore { get; set; }
}
