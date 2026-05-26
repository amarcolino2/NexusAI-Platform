using MongoDB.Driver;
using NexusAI.Modules.PromptManagement.Domain.Aggregates;
using NexusAI.Modules.PromptManagement.Domain.Repositories;
using NexusAI.Modules.PromptManagement.Infrastructure.Persistence;

namespace NexusAI.Modules.PromptManagement.Infrastructure.Repositories;

public sealed class PromptTemplateRepository : IPromptTemplateRepository
{
    private readonly IMongoCollection<PromptTemplateDocument> _col;

    public PromptTemplateRepository(PromptManagementDbContext ctx) => _col = ctx.PromptTemplates;

    public async Task<PromptTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var doc = await _col.Find(d => d.Id == id.ToString() && d.IsActive).FirstOrDefaultAsync(ct);
        return doc is null ? null : Map(doc);
    }

    public async Task<IReadOnlyList<PromptTemplate>> GetByWorkspaceAsync(Guid workspaceId, CancellationToken ct = default)
    {
        var docs = await _col.Find(d => d.WorkspaceId == workspaceId.ToString() && d.IsActive).ToListAsync(ct);
        return docs.Select(Map).ToList();
    }

    public async Task AddAsync(PromptTemplate template, CancellationToken ct = default)
        => await _col.InsertOneAsync(MapToDoc(template), cancellationToken: ct);

    public async Task UpdateAsync(PromptTemplate template, CancellationToken ct = default)
        => await _col.ReplaceOneAsync(d => d.Id == template.Id.ToString(), MapToDoc(template), cancellationToken: ct);

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
        => await _col.UpdateOneAsync(
            d => d.Id == id.ToString(),
            Builders<PromptTemplateDocument>.Update.Set(d => d.IsActive, false), cancellationToken: ct);

    private static PromptTemplate Map(PromptTemplateDocument d)
    {
        var t = (PromptTemplate)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(PromptTemplate));
        typeof(NexusAI.SharedKernel.Domain.Entity).GetProperty("Id")!.SetValue(t, Guid.Parse(d.Id));
        typeof(PromptTemplate).GetProperty("Name")!.SetValue(t, d.Name);
        typeof(PromptTemplate).GetProperty("Description")!.SetValue(t, d.Description);
        typeof(PromptTemplate).GetProperty("Template")!.SetValue(t, d.Template);
        typeof(PromptTemplate).GetProperty("Variables")!.SetValue(t, (IReadOnlyList<string>)d.Variables);
        typeof(PromptTemplate).GetProperty("WorkspaceId")!.SetValue(t, Guid.Parse(d.WorkspaceId));
        typeof(PromptTemplate).GetProperty("Version")!.SetValue(t, d.Version);
        typeof(PromptTemplate).GetProperty("IsActive")!.SetValue(t, d.IsActive);
        typeof(PromptTemplate).GetProperty("CreatedAt")!.SetValue(t, d.CreatedAt);
        typeof(PromptTemplate).GetProperty("UpdatedAt")!.SetValue(t, d.UpdatedAt);
        return t;
    }

    private static PromptTemplateDocument MapToDoc(PromptTemplate t) => new()
    {
        Id = t.Id.ToString(),
        Name = t.Name,
        Description = t.Description,
        Template = t.Template,
        Variables = t.Variables.ToList(),
        WorkspaceId = t.WorkspaceId.ToString(),
        Version = t.Version,
        IsActive = t.IsActive,
        CreatedAt = t.CreatedAt,
        UpdatedAt = t.UpdatedAt
    };
}
