using NexusAI.Modules.Identity.Domain.Aggregates;
using NexusAI.Modules.Identity.Domain.ValueObjects;

namespace NexusAI.Modules.Identity.Infrastructure.Persistence;

/// <summary>
/// Provides a reconstitution factory for the User aggregate,
/// bypassing the domain constructor to restore persisted state.
/// </summary>
public static class UserFactory
{
    public static User Reconstitute(
        Guid id,
        Email email,
        HashedPassword passwordHash,
        string displayName,
        Guid workspaceId,
        string role,
        string? refreshTokenHash,
        DateTime? refreshTokenExpiresAt,
        bool isActive,
        DateTime createdAt,
        DateTime? updatedAt)
    {
        // Populate via object initializer on a default-constructed instance (private ctor)
        var user = (User)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(User));

        typeof(NexusAI.SharedKernel.Domain.Entity)
            .GetProperty("Id")!
            .SetValue(user, id);

        typeof(User).GetProperty("Email")!.SetValue(user, email);
        typeof(User).GetProperty("Password")!.SetValue(user, passwordHash);
        typeof(User).GetProperty("DisplayName")!.SetValue(user, displayName);
        typeof(User).GetProperty("WorkspaceId")!.SetValue(user, workspaceId);
        typeof(User).GetProperty("Role")!.SetValue(user, role);
        typeof(User).GetProperty("RefreshTokenHash")!.SetValue(user, refreshTokenHash);
        typeof(User).GetProperty("RefreshTokenExpiresAt")!.SetValue(user, refreshTokenExpiresAt);
        typeof(User).GetProperty("IsActive")!.SetValue(user, isActive);
        typeof(User).GetProperty("CreatedAt")!.SetValue(user, createdAt);
        typeof(User).GetProperty("UpdatedAt")!.SetValue(user, updatedAt);

        return user;
    }
}
