using NexusAI.Modules.Identity.Contracts.DTOs;

namespace NexusAI.Modules.Identity.Application.Services;

public interface IJwtTokenService
{
    string GenerateAccessToken(Guid userId, string email, string workspaceId, string role);
    string GenerateRefreshToken();
    AuthTokenDto BuildTokenDto(Guid userId, string email, Guid workspaceId, string workspaceName, string role);
}
