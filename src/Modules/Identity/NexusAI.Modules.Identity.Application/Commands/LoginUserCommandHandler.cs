using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Identity.Contracts.Commands;
using NexusAI.Modules.Identity.Contracts.DTOs;
using NexusAI.Modules.Identity.Domain.Repositories;
using NexusAI.Modules.Identity.Application.Services;

namespace NexusAI.Modules.Identity.Application.Commands;

public sealed class LoginUserCommandHandler : IRequestHandler<LoginUserCommand, Result<AuthTokenDto>>
{
    private readonly IUserRepository _userRepo;
    private readonly IWorkspaceRepository _workspaceRepo;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtService;

    public LoginUserCommandHandler(
        IUserRepository userRepo,
        IWorkspaceRepository workspaceRepo,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtService)
    {
        _userRepo = userRepo;
        _workspaceRepo = workspaceRepo;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
    }

    public async Task<Result<AuthTokenDto>> Handle(LoginUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _userRepo.GetByEmailAsync(request.Email, cancellationToken);

        if (user is null || !_passwordHasher.Verify(request.Password, user.Password.Hash))
            return Result.Failure<AuthTokenDto>(new Error("INVALID_CREDENTIALS", "Email or password is incorrect.", ErrorType.Unauthorized));

        if (!user.IsActive)
            return Result.Failure<AuthTokenDto>(new Error("ACCOUNT_DISABLED", "This account has been disabled.", ErrorType.Forbidden));

        var workspace = await _workspaceRepo.GetByIdAsync(user.WorkspaceId, cancellationToken);

        var tokenDto = _jwtService.BuildTokenDto(
            user.Id, user.Email.Value, user.WorkspaceId,
            workspace?.Name.Value ?? "Unknown", user.Role);

        var refreshHash = _passwordHasher.Hash(tokenDto.RefreshToken);
        user.SetRefreshToken(refreshHash, tokenDto.ExpiresAt.AddDays(30));
        await _userRepo.UpdateAsync(user, cancellationToken);

        return Result.Success(tokenDto);
    }
}
