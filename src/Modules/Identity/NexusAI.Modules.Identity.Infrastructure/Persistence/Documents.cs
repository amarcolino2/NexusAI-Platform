using MongoDB.Bson.Serialization.Attributes;

namespace NexusAI.Modules.Identity.Infrastructure.Persistence;

[MongoDB.Bson.Serialization.Attributes.BsonIgnoreExtraElements]
public sealed class UserDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string WorkspaceId { get; set; } = string.Empty;
    public string Role { get; set; } = "User";
    public string? RefreshTokenHash { get; set; }
    public DateTime? RefreshTokenExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

[MongoDB.Bson.Serialization.Attributes.BsonIgnoreExtraElements]
public sealed class WorkspaceDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
