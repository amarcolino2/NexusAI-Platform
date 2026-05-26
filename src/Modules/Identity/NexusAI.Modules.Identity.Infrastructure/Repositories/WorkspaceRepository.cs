using MongoDB.Driver;
using NexusAI.Modules.Identity.Domain.Aggregates;
using NexusAI.Modules.Identity.Domain.Repositories;
using NexusAI.Modules.Identity.Domain.ValueObjects;
using NexusAI.Modules.Identity.Infrastructure.Persistence;

namespace NexusAI.Modules.Identity.Infrastructure.Repositories;

public sealed class WorkspaceRepository : IWorkspaceRepository
{
    private readonly IMongoCollection<WorkspaceDocument> _collection;

    public WorkspaceRepository(IdentityDbContext dbContext) =>
        _collection = dbContext.Workspaces;

    public async Task<Workspace?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var doc = await _collection
            .Find(w => w.Id == id.ToString())
            .FirstOrDefaultAsync(cancellationToken);
        return doc is null ? null : MapToDomain(doc);
    }

    public async Task AddAsync(Workspace workspace, CancellationToken cancellationToken = default)
    {
        await _collection.InsertOneAsync(MapToDocument(workspace), cancellationToken: cancellationToken);
    }

    public async Task UpdateAsync(Workspace workspace, CancellationToken cancellationToken = default)
    {
        var doc = MapToDocument(workspace);
        await _collection.ReplaceOneAsync(
            w => w.Id == workspace.Id.ToString(), doc,
            new ReplaceOptions { IsUpsert = false },
            cancellationToken);
    }

    private static Workspace MapToDomain(WorkspaceDocument doc)
    {
        var workspace = (Workspace)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Workspace));

        typeof(NexusAI.SharedKernel.Domain.Entity)
            .GetProperty("Id")!
            .SetValue(workspace, Guid.Parse(doc.Id));

        typeof(Workspace).GetProperty("Name")!.SetValue(workspace, WorkspaceName.Create(doc.Name));
        typeof(Workspace).GetProperty("OwnerId")!.SetValue(workspace, Guid.Parse(doc.OwnerId));
        typeof(Workspace).GetProperty("IsActive")!.SetValue(workspace, doc.IsActive);
        typeof(Workspace).GetProperty("CreatedAt")!.SetValue(workspace, doc.CreatedAt);
        typeof(Workspace).GetProperty("UpdatedAt")!.SetValue(workspace, doc.UpdatedAt);

        return workspace;
    }

    private static WorkspaceDocument MapToDocument(Workspace workspace) => new()
    {
        Id = workspace.Id.ToString(),
        Name = workspace.Name.Value,
        OwnerId = workspace.OwnerId.ToString(),
        IsActive = workspace.IsActive,
        CreatedAt = workspace.CreatedAt,
        UpdatedAt = workspace.UpdatedAt
    };
}
