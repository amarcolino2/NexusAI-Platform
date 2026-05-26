namespace NexusAI.Modules.Conversation.Contracts.DTOs;

public sealed record ConversationDto(
    Guid Id,
    string Title,
    Guid KnowledgeBaseId,
    string UserId,
    int MessageCount,
    DateTime CreatedAt,
    DateTime? LastMessageAt);

public sealed record MessageDto(
    Guid Id,
    Guid ConversationId,
    string Role,
    string Content,
    int? PromptTokens,
    int? CompletionTokens,
    DateTime CreatedAt);
