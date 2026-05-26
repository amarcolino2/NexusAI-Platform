using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Identity.Contracts.Commands;
using NexusAI.Modules.Identity.Contracts.DTOs;
using NexusAI.Modules.Identity.Domain.Aggregates;
using NexusAI.Modules.Identity.Domain.Repositories;
using NexusAI.Modules.Identity.Domain.ValueObjects;
using NexusAI.Modules.Identity.Application.Services;

namespace NexusAI.Modules.Identity.Application.Commands;

public sealed class RegisterUserCommandHandler : IRequestHandler<RegisterUserCommand, Result<AuthTokenDto>>
{
    private readonly IUserRepository _userRepo;
    private readonly IWorkspaceRepository _workspaceRepo;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtService;

    public RegisterUserCommandHandler(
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

    public async Task<Result<AuthTokenDto>> Handle(RegisterUserCommand request, CancellationToken cancellationToken)
    {
        if (await _userRepo.ExistsWithEmailAsync(request.Email, cancellationToken))
            return Result.Failure<AuthTokenDto>(new Error("EMAIL_TAKEN", "An account with this email already exists.", ErrorType.Conflict));

        var email = Email.Create(request.Email);
        var workspaceName = WorkspaceName.Create(request.WorkspaceName);
        var passwordHash = HashedPassword.FromHash(_passwordHasher.Hash(request.Password));

        var workspace = Workspace.Create(workspaceName, Guid.Empty); // owner set after user creation
        var user = User.Create(email, passwordHash, request.DisplayName, workspace.Id);

        await _workspaceRepo.AddAsync(workspace, cancellationToken);
        await _userRepo.AddAsync(user, cancellationToken);

        var tokenDto = _jwtService.BuildTokenDto(user.Id, email.Value, workspace.Id, workspaceName.Value, user.Role);

        var refreshHash = _passwordHasher.Hash(tokenDto.RefreshToken);
        user.SetRefreshToken(refreshHash, tokenDto.ExpiresAt.AddDays(30));
        await _userRepo.UpdateAsync(user, cancellationToken);

        return Result.Success(tokenDto);
    }
}
