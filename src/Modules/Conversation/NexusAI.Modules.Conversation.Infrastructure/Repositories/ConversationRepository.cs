using MongoDB.Driver;
using NexusAI.Modules.Conversation.Domain.Aggregates;
using NexusAI.Modules.Conversation.Domain.Repositories;
using NexusAI.Modules.Conversation.Infrastructure.Persistence;

namespace NexusAI.Modules.Conversation.Infrastructure.Repositories;

public sealed class ConversationRepository : IConversationRepository
{
    private readonly IMongoCollection<ConversationDocument> _col;

    public ConversationRepository(ConversationDbContext ctx) => _col = ctx.Conversations;

    public async Task<Conversation?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var doc = await _col.Find(c => c.Id == id.ToString() && c.IsActive).FirstOrDefaultAsync(ct);
        return doc is null ? null : Map(doc);
    }

    public async Task<IReadOnlyList<Conversation>> GetByUserAsync(string userId, CancellationToken ct = default)
    {
        var docs = await _col.Find(c => c.UserId == userId && c.IsActive).ToListAsync(ct);
        return docs.Select(Map).ToList();
    }

    public async Task AddAsync(Conversation conv, CancellationToken ct = default)
        => await _col.InsertOneAsync(MapToDoc(conv), cancellationToken: ct);

    public async Task UpdateAsync(Conversation conv, CancellationToken ct = default)
        => await _col.ReplaceOneAsync(c => c.Id == conv.Id.ToString(), MapToDoc(conv), cancellationToken: ct);

    private static Conversation Map(ConversationDocument d)
    {
        var conv = (Conversation)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Conversation));
        typeof(NexusAI.SharedKernel.Domain.Entity).GetProperty("Id")!.SetValue(conv, Guid.Parse(d.Id));
        typeof(Conversation).GetProperty("Title")!.SetValue(conv, d.Title);
        typeof(Conversation).GetProperty("KnowledgeBaseId")!.SetValue(conv, Guid.Parse(d.KnowledgeBaseId));
        typeof(Conversation).GetProperty("UserId")!.SetValue(conv, d.UserId);
        typeof(Conversation).GetProperty("IsActive")!.SetValue(conv, d.IsActive);
        typeof(Conversation).GetProperty("CreatedAt")!.SetValue(conv, d.CreatedAt);
        typeof(Conversation).GetProperty("LastMessageAt")!.SetValue(conv, d.LastMessageAt);
        return conv;
    }

    private static ConversationDocument MapToDoc(Conversation c) => new()
    {
        Id = c.Id.ToString(),
        Title = c.Title,
        KnowledgeBaseId = c.KnowledgeBaseId.ToString(),
        UserId = c.UserId,
        IsActive = c.IsActive,
        CreatedAt = c.CreatedAt,
        LastMessageAt = c.LastMessageAt,
        Messages = c.Messages.Select(m => new MessageDocument
        {
            Id = m.Id.ToString(),
            Content = m.Content,
            Role = m.Role.ToString().ToLowerInvariant(),
            PromptTokens = m.PromptTokens,
            CompletionTokens = m.CompletionTokens,
            CreatedAt = m.CreatedAt
        }).ToList()
    };
}
