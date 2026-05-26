using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.KnowledgeBase.Contracts.Commands;
using NexusAI.Modules.KnowledgeBase.Contracts.DTOs;
using NexusAI.Modules.KnowledgeBase.Domain.Repositories;

namespace NexusAI.Modules.KnowledgeBase.Application.Commands;

public sealed class CreateKnowledgeBaseCommandHandler
    : IRequestHandler<CreateKnowledgeBaseCommand, Result<KnowledgeBaseDto>>
{
    private readonly IKnowledgeBaseRepository _repo;

    public CreateKnowledgeBaseCommandHandler(IKnowledgeBaseRepository repo) => _repo = repo;

    public async Task<Result<KnowledgeBaseDto>> Handle(
        CreateKnowledgeBaseCommand request,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(request.WorkspaceId, out var workspaceId))
            return Result.Failure<KnowledgeBaseDto>(new Error("INVALID_WORKSPACE", "Invalid workspace identifier.", ErrorType.Validation));

        var kb = Domain.Aggregates.KnowledgeBase.Create(
            request.Name, request.Description, workspaceId);

        await _repo.AddAsync(kb, cancellationToken);

        return Result.Success(new KnowledgeBaseDto(
            kb.Id, kb.Name, kb.Description,
            request.WorkspaceId, 0, kb.CreatedAt));
    }
}
