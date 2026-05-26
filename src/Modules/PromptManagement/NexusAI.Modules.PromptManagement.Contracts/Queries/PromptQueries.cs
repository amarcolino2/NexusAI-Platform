using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.PromptManagement.Contracts.DTOs;

namespace NexusAI.Modules.PromptManagement.Contracts.Queries;

public sealed record GetPromptTemplatesQuery(string WorkspaceId) : IRequest<Result<IReadOnlyList<PromptTemplateDto>>>;
public sealed record GetPromptTemplateByIdQuery(Guid Id) : IRequest<Result<PromptTemplateDto>>;
