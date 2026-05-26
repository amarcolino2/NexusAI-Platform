namespace NexusAI.Modules.AIOrchestration.Contracts.DTOs;

public sealed record RagResponseDto(
    string Answer,
    IReadOnlyList<SourceReferenceDto> Sources,
    string Provider,
    int PromptTokens,
    int CompletionTokens,
    bool FromCache,
    TimeSpan Duration);

public sealed record SourceReferenceDto(
    Guid ChunkId,
    Guid DocumentId,
    string Text,
    double Score);

/// <summary>A single turn in the conversation history passed to the RAG pipeline.</summary>
public sealed record ConversationTurnDto(string Role, string Content);
