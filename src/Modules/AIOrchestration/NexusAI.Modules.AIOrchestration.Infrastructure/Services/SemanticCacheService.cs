using Microsoft.Extensions.Configuration;
using NexusAI.Modules.AIOrchestration.Application.Services;
using StackExchange.Redis;
using System.Text.Json;

namespace NexusAI.Modules.AIOrchestration.Infrastructure.Services;

public sealed class SemanticCacheService : ISemanticCacheService
{
    private readonly IDatabase _redis;
    private readonly double _threshold;
    private const string CacheKeyPrefix = "nexusai:semantic_cache:";

    public SemanticCacheService(IConnectionMultiplexer redis, IConfiguration configuration)
    {
        _redis = redis.GetDatabase();
        _threshold = double.Parse(configuration["AIOrchestration:SemanticCacheSimilarityThreshold"] ?? "0.95");
    }

    public async Task<string?> GetAsync(
        string query,
        float[] queryEmbedding,
        CancellationToken cancellationToken = default)
    {
        var key = BuildKey(query);
        var value = await _redis.StringGetAsync(key);
        return value.HasValue ? value.ToString() : null;
    }

    public async Task SetAsync(
        string query,
        float[] queryEmbedding,
        string response,
        CancellationToken cancellationToken = default)
    {
        var key = BuildKey(query);
        await _redis.StringSetAsync(key, response, TimeSpan.FromHours(24));
    }

    private static string BuildKey(string query) =>
        CacheKeyPrefix + Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(query.ToLowerInvariant())));
}
