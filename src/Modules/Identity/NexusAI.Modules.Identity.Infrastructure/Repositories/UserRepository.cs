using MongoDB.Driver;
using NexusAI.Modules.Identity.Domain.Aggregates;
using NexusAI.Modules.Identity.Domain.Repositories;
using NexusAI.Modules.Identity.Domain.ValueObjects;
using NexusAI.Modules.Identity.Infrastructure.Persistence;

namespace NexusAI.Modules.Identity.Infrastructure.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly IMongoCollection<UserDocument> _collection;

    public UserRepository(IdentityDbContext dbContext) =>
        _collection = dbContext.Users;

    public async Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var doc = await _collection
            .Find(u => u.Id == id.ToString())
            .FirstOrDefaultAsync(cancellationToken);
        return doc is null ? null : MapToDomain(doc);
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var doc = await _collection
            .Find(u => u.Email == email.ToLowerInvariant())
            .FirstOrDefaultAsync(cancellationToken);
        return doc is null ? null : MapToDomain(doc);
    }

    public async Task AddAsync(User user, CancellationToken cancellationToken = default)
    {
        await _collection.InsertOneAsync(MapToDocument(user), cancellationToken: cancellationToken);
    }

    public async Task UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        var doc = MapToDocument(user);
        await _collection.ReplaceOneAsync(
            u => u.Id == user.Id.ToString(), doc,
            new ReplaceOptions { IsUpsert = false },
            cancellationToken);
    }

    public async Task<bool> ExistsWithEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return await _collection
            .Find(u => u.Email == email.ToLowerInvariant())
            .AnyAsync(cancellationToken);
    }

    private static User MapToDomain(UserDocument doc)
    {
        // Using reflection-free approach via factory-style reconstruction
        return UserFactory.Reconstitute(
            id: Guid.Parse(doc.Id),
            email: Email.Create(doc.Email),
            passwordHash: HashedPassword.FromHash(doc.PasswordHash),
            displayName: doc.DisplayName,
            workspaceId: Guid.Parse(doc.WorkspaceId),
            role: doc.Role,
            refreshTokenHash: doc.RefreshTokenHash,
            refreshTokenExpiresAt: doc.RefreshTokenExpiresAt,
            isActive: doc.IsActive,
            createdAt: doc.CreatedAt,
            updatedAt: doc.UpdatedAt);
    }

    private static UserDocument MapToDocument(User user) => new()
    {
        Id = user.Id.ToString(),
        Email = user.Email.Value,
        PasswordHash = user.Password.Hash,
        DisplayName = user.DisplayName,
        WorkspaceId = user.WorkspaceId.ToString(),
        Role = user.Role,
        RefreshTokenHash = user.RefreshTokenHash,
        RefreshTokenExpiresAt = user.RefreshTokenExpiresAt,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt,
        UpdatedAt = user.UpdatedAt
    };
}
