namespace NexusAI.Modules.Identity.Contracts.DTOs;

public sealed record AuthTokenDto(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    UserProfileDto User);

public sealed record UserProfileDto(
    Guid Id,
    string Email,
    string DisplayName,
    string WorkspaceId,
    string WorkspaceName,
    string Role,
    DateTime CreatedAt);
