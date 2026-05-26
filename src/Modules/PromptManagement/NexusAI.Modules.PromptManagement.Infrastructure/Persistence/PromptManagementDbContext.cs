using MongoDB.Driver;
using Microsoft.Extensions.Configuration;

namespace NexusAI.Modules.PromptManagement.Infrastructure.Persistence;

public sealed class PromptManagementDbContext
{
    private readonly IMongoDatabase _db;

    public PromptManagementDbContext(IConfiguration configuration)
    {
        var cs = configuration.GetConnectionString("MongoDB") ?? "mongodb://localhost:27017";
        var dbName = configuration["MongoDB:DatabaseName"] ?? "nexusai";
        _db = new MongoClient(cs).GetDatabase(dbName);
    }

    public IMongoCollection<PromptTemplateDocument> PromptTemplates =>
        _db.GetCollection<PromptTemplateDocument>("pm_prompt_templates");
}

public sealed class PromptTemplateDocument
{
    [MongoDB.Bson.Serialization.Attributes.BsonId]
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Template { get; set; } = string.Empty;
    public List<string> Variables { get; set; } = new();
    public string WorkspaceId { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
