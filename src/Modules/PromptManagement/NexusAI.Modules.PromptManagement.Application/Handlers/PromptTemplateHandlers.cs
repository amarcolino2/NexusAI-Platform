using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.PromptManagement.Contracts.Commands;
using NexusAI.Modules.PromptManagement.Contracts.DTOs;
using NexusAI.Modules.PromptManagement.Contracts.Queries;
using NexusAI.Modules.PromptManagement.Domain.Aggregates;
using NexusAI.Modules.PromptManagement.Domain.Repositories;

namespace NexusAI.Modules.PromptManagement.Application.Handlers;

public sealed class CreatePromptTemplateCommandHandler
    : IRequestHandler<CreatePromptTemplateCommand, Result<PromptTemplateDto>>
{
    private readonly IPromptTemplateRepository _repo;
    public CreatePromptTemplateCommandHandler(IPromptTemplateRepository repo) => _repo = repo;

    public async Task<Result<PromptTemplateDto>> Handle(CreatePromptTemplateCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.WorkspaceId, out var wsId))
            return Result.Failure<PromptTemplateDto>(new Error("INVALID_WORKSPACE", "Invalid workspace.", ErrorType.Validation));

        var template = PromptTemplate.Create(request.Name, request.Description, request.Template, request.Variables, wsId);
        await _repo.AddAsync(template, ct);
        return Result.Success(ToDto(template));
    }
}

public sealed class UpdatePromptTemplateCommandHandler
    : IRequestHandler<UpdatePromptTemplateCommand, Result<PromptTemplateDto>>
{
    private readonly IPromptTemplateRepository _repo;
    public UpdatePromptTemplateCommandHandler(IPromptTemplateRepository repo) => _repo = repo;

    public async Task<Result<PromptTemplateDto>> Handle(UpdatePromptTemplateCommand request, CancellationToken ct)
    {
        var template = await _repo.GetByIdAsync(request.Id, ct);
        if (template is null)
            return Result.Failure<PromptTemplateDto>(new Error("NOT_FOUND", "Prompt template not found.", ErrorType.NotFound));

        template.Update(request.Name, request.Description, request.Template, request.Variables);
        await _repo.UpdateAsync(template, ct);
        return Result.Success(ToDto(template));
    }
}

public sealed class GetPromptTemplatesQueryHandler
    : IRequestHandler<GetPromptTemplatesQuery, Result<IReadOnlyList<PromptTemplateDto>>>
{
    private readonly IPromptTemplateRepository _repo;
    public GetPromptTemplatesQueryHandler(IPromptTemplateRepository repo) => _repo = repo;

    public async Task<Result<IReadOnlyList<PromptTemplateDto>>> Handle(GetPromptTemplatesQuery request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.WorkspaceId, out var wsId))
            return Result.Success<IReadOnlyList<PromptTemplateDto>>(Array.Empty<PromptTemplateDto>());

        var items = await _repo.GetByWorkspaceAsync(wsId, ct);
        return Result.Success<IReadOnlyList<PromptTemplateDto>>(items.Select(ToDto).ToList());
    }
}

public sealed class GetPromptTemplateByIdQueryHandler
    : IRequestHandler<GetPromptTemplateByIdQuery, Result<PromptTemplateDto>>
{
    private readonly IPromptTemplateRepository _repo;
    public GetPromptTemplateByIdQueryHandler(IPromptTemplateRepository repo) => _repo = repo;

    public async Task<Result<PromptTemplateDto>> Handle(GetPromptTemplateByIdQuery request, CancellationToken ct)
    {
        var template = await _repo.GetByIdAsync(request.Id, ct);
        return template is null
            ? Result.Failure<PromptTemplateDto>(new Error("NOT_FOUND", "Prompt template not found.", ErrorType.NotFound))
            : Result.Success(ToDto(template));
    }
}

public sealed class DeletePromptTemplateCommandHandler : IRequestHandler<DeletePromptTemplateCommand, Result>
{
    private readonly IPromptTemplateRepository _repo;
    public DeletePromptTemplateCommandHandler(IPromptTemplateRepository repo) => _repo = repo;

    public async Task<Result> Handle(DeletePromptTemplateCommand request, CancellationToken ct)
    {
        await _repo.DeleteAsync(request.Id, ct);
        return Result.Success();
    }
}

internal static class PromptTemplateMappings
{
    public static PromptTemplateDto ToDto(PromptTemplate t) => new(
        t.Id, t.Name, t.Description, t.Template, t.Variables,
        t.WorkspaceId.ToString(), t.Version, t.CreatedAt, t.UpdatedAt);
}
