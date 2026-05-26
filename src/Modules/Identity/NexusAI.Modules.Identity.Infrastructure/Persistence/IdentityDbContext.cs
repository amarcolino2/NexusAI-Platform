using MongoDB.Driver;
using Microsoft.Extensions.Configuration;

namespace NexusAI.Modules.Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext
{
    private readonly IMongoDatabase _db;

    public IdentityDbContext(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("MongoDB") ?? "mongodb://localhost:27017";
        var databaseName = configuration["MongoDB:DatabaseName"] ?? "nexusai";
        var client = new MongoClient(connectionString);
        _db = client.GetDatabase(databaseName);
    }

    public IMongoCollection<UserDocument> Users =>
        _db.GetCollection<UserDocument>("identity_users");

    public IMongoCollection<WorkspaceDocument> Workspaces =>
        _db.GetCollection<WorkspaceDocument>("identity_workspaces");
}
