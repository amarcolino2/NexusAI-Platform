using NexusAI.SharedKernel.Domain;
using NexusAI.Modules.Identity.Domain.ValueObjects;
using NexusAI.Modules.Identity.Domain.Events;

namespace NexusAI.Modules.Identity.Domain.Aggregates;

public sealed class User : AggregateRoot
{
    public Email Email { get; private set; } = null!;
    public HashedPassword Password { get; private set; } = null!;
    public string DisplayName { get; private set; } = string.Empty;
    public Guid WorkspaceId { get; private set; }
    public string Role { get; private set; } = "User";
    public string? RefreshTokenHash { get; private set; }
    public DateTime? RefreshTokenExpiresAt { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private User() { }

    public static User Create(
        Email email,
        HashedPassword password,
        string displayName,
        Guid workspaceId)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            Password = password,
            DisplayName = displayName.Trim(),
            WorkspaceId = workspaceId,
            CreatedAt = DateTime.UtcNow
        };

        user.RaiseDomainEvent(new UserRegisteredEvent(user.Id, email.Value, workspaceId));
        return user;
    }

    public void SetRefreshToken(string tokenHash, DateTime expiresAt)
    {
        RefreshTokenHash = tokenHash;
        RefreshTokenExpiresAt = expiresAt;
        UpdatedAt = DateTime.UtcNow;
    }

    public void RevokeRefreshToken()
    {
        RefreshTokenHash = null;
        RefreshTokenExpiresAt = null;
        UpdatedAt = DateTime.UtcNow;
    }

    public bool IsRefreshTokenValid(string tokenHash) =>
        RefreshTokenHash == tokenHash &&
        RefreshTokenExpiresAt > DateTime.UtcNow;

    public void Deactivate()
    {
        IsActive = false;
        UpdatedAt = DateTime.UtcNow;
    }
}
