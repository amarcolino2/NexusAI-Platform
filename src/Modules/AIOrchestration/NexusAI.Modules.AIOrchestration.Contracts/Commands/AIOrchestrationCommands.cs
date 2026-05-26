using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.AIOrchestration.Contracts.DTOs;

namespace NexusAI.Modules.AIOrchestration.Contracts.Commands;

public sealed record RagQueryCommand(
    string Query,
    Guid KnowledgeBaseId,
    string? ConversationId = null,
    string? SystemPrompt = null,
    int MaxTokens = 1024,
    float Temperature = 0.7f,
    IReadOnlyList<ConversationTurnDto>? History = null) : IRequest<Result<RagResponseDto>>;
