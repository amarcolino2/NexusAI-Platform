using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.PromptManagement.Contracts.DTOs;

namespace NexusAI.Modules.PromptManagement.Contracts.Commands;

public sealed record CreatePromptTemplateCommand(
    string Name,
    string Description,
    string Template,
    IReadOnlyList<string> Variables,
    string WorkspaceId = "") : IRequest<Result<PromptTemplateDto>>;

public sealed record UpdatePromptTemplateCommand(
    string Name,
    string Description,
    string Template,
    IReadOnlyList<string> Variables,
    Guid Id = default) : IRequest<Result<PromptTemplateDto>>;

public sealed record DeletePromptTemplateCommand(Guid Id) : IRequest<Result>;
