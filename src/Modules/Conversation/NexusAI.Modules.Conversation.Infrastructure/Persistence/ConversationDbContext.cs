using MongoDB.Driver;
using Microsoft.Extensions.Configuration;

namespace NexusAI.Modules.Conversation.Infrastructure.Persistence;

public sealed class ConversationDbContext
{
    private readonly IMongoDatabase _db;

    public ConversationDbContext(IConfiguration configuration)
    {
        var cs = configuration.GetConnectionString("MongoDB") ?? "mongodb://localhost:27017";
        var dbName = configuration["MongoDB:DatabaseName"] ?? "nexusai";
        _db = new MongoClient(cs).GetDatabase(dbName);
    }

    public IMongoCollection<ConversationDocument> Conversations =>
        _db.GetCollection<ConversationDocument>("conv_conversations");
}

public sealed class ConversationDocument
{
    [MongoDB.Bson.Serialization.Attributes.BsonId]
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string KnowledgeBaseId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? LastMessageAt { get; set; }
    public List<MessageDocument> Messages { get; set; } = new();
}

public sealed class MessageDocument
{
    public string Id { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public int? PromptTokens { get; set; }
    public int? CompletionTokens { get; set; }
    public DateTime CreatedAt { get; set; }
}
