namespace NexusAI.Modules.PromptManagement.Contracts.DTOs;

public sealed record PromptTemplateDto(
    Guid Id,
    string Name,
    string Description,
    string Template,
    IReadOnlyList<string> Variables,
    string WorkspaceId,
    int Version,
    DateTime CreatedAt,
    DateTime? UpdatedAt);
