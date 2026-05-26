using MongoDB.Driver;
using Microsoft.Extensions.Configuration;

namespace NexusAI.Modules.KnowledgeBase.Infrastructure.Persistence;

public sealed class KnowledgeBaseDbContext
{
    private readonly IMongoDatabase _db;

    public KnowledgeBaseDbContext(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("MongoDB") ?? "mongodb://localhost:27017";
        var databaseName = configuration["MongoDB:DatabaseName"] ?? "nexusai";
        _db = new MongoClient(connectionString).GetDatabase(databaseName);
    }

    public IMongoCollection<KnowledgeBaseDocument> KnowledgeBases =>
        _db.GetCollection<KnowledgeBaseDocument>("kb_knowledge_bases");

    public IMongoCollection<DocumentRecord> Documents =>
        _db.GetCollection<DocumentRecord>("kb_documents");
}

public sealed class KnowledgeBaseDocument
{
    [MongoDB.Bson.Serialization.Attributes.BsonId]
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string WorkspaceId { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public sealed class DocumentRecord
{
    [MongoDB.Bson.Serialization.Attributes.BsonId]
    public string Id { get; set; } = string.Empty;
    public string KnowledgeBaseId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public int ChunkCount { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
}
