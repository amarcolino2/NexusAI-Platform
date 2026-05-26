namespace NexusAI.Modules.Observability.Contracts.DTOs;

public sealed record SystemHealthDto(
    string Status,
    IReadOnlyDictionary<string, string> Components,
    DateTime CheckedAt);

public sealed record UsageMetricsDto(
    string WorkspaceId,
    long TotalQueries,
    long TotalTokensUsed,
    long DocumentsIngested,
    long CacheHits,
    long CacheMisses,
    double CacheHitRate,
    DateTime From,
    DateTime To);
