using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Identity.Contracts.Commands;
using NexusAI.Modules.Identity.Contracts.DTOs;
using NexusAI.Modules.Identity.Domain.Repositories;

namespace NexusAI.Modules.Identity.Application.Queries;

public sealed class GetUserProfileQueryHandler : IRequestHandler<GetUserProfileQuery, Result<UserProfileDto>>
{
    private readonly IUserRepository _userRepo;
    private readonly IWorkspaceRepository _workspaceRepo;

    public GetUserProfileQueryHandler(IUserRepository userRepo, IWorkspaceRepository workspaceRepo)
    {
        _userRepo = userRepo;
        _workspaceRepo = workspaceRepo;
    }

    public async Task<Result<UserProfileDto>> Handle(GetUserProfileQuery request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(request.UserId, out var userId))
            return Result.Failure<UserProfileDto>(new Error("INVALID_USER_ID", "Invalid user identifier.", ErrorType.Validation));

        var user = await _userRepo.GetByIdAsync(userId, cancellationToken);
        if (user is null)
            return Result.Failure<UserProfileDto>(new Error("USER_NOT_FOUND", "User not found.", ErrorType.NotFound));

        var workspace = await _workspaceRepo.GetByIdAsync(user.WorkspaceId, cancellationToken);

        return Result.Success(new UserProfileDto(
            user.Id,
            user.Email.Value,
            user.DisplayName,
            user.WorkspaceId.ToString(),
            workspace?.Name.Value ?? "Unknown",
            user.Role,
            user.CreatedAt));
    }
}
