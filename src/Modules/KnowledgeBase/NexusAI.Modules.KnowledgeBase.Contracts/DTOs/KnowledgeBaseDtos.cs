namespace NexusAI.Modules.KnowledgeBase.Contracts.DTOs;

public sealed record KnowledgeBaseDto(
    Guid Id,
    string Name,
    string Description,
    string WorkspaceId,
    int DocumentCount,
    DateTime CreatedAt);

public sealed record DocumentDto(
    Guid Id,
    Guid KnowledgeBaseId,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string Status,
    string StoragePath,
    int ChunkCount,
    DateTime CreatedAt,
    DateTime? ProcessedAt);
