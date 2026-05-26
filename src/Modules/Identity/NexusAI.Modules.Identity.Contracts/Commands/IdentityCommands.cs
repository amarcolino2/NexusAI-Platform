using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Identity.Contracts.DTOs;

namespace NexusAI.Modules.Identity.Contracts.Commands;

public sealed record RegisterUserCommand(
    string Email,
    string Password,
    string DisplayName,
    string WorkspaceName) : IRequest<Result<AuthTokenDto>>;

public sealed record LoginUserCommand(
    string Email,
    string Password) : IRequest<Result<AuthTokenDto>>;

public sealed record RefreshTokenCommand(
    string RefreshToken) : IRequest<Result<AuthTokenDto>>;

public sealed record GetUserProfileQuery(
    string UserId) : IRequest<Result<UserProfileDto>>;
