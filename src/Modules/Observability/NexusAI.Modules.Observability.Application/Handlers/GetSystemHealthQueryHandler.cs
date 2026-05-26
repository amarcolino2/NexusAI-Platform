using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Observability.Contracts.DTOs;
using NexusAI.Modules.Observability.Contracts.Queries;
using StackExchange.Redis;
using MongoDB.Driver;
using Microsoft.Extensions.Configuration;

namespace NexusAI.Modules.Observability.Application.Handlers;

public sealed class GetSystemHealthQueryHandler
    : IRequestHandler<GetSystemHealthQuery, Result<SystemHealthDto>>
{
    private readonly IConnectionMultiplexer _redis;
    private readonly IMongoClient _mongoClient;

    public GetSystemHealthQueryHandler(IConnectionMultiplexer redis, IMongoClient mongoClient)
    {
        _redis = redis;
        _mongoClient = mongoClient;
    }

    public async Task<Result<SystemHealthDto>> Handle(GetSystemHealthQuery request, CancellationToken ct)
    {
        var components = new Dictionary<string, string>();

        try { components["redis"] = _redis.IsConnected ? "healthy" : "degraded"; }
        catch { components["redis"] = "unhealthy"; }

        try
        {
            await _mongoClient.GetDatabase("admin").RunCommandAsync<MongoDB.Bson.BsonDocument>(
                new MongoDB.Bson.BsonDocument("ping", 1), cancellationToken: ct);
            components["mongodb"] = "healthy";
        }
        catch { components["mongodb"] = "unhealthy"; }

        var overall = components.Values.All(v => v == "healthy") ? "healthy"
            : components.Values.Any(v => v == "unhealthy") ? "unhealthy" : "degraded";

        return Result.Success(new SystemHealthDto(overall, components, DateTime.UtcNow));
    }
}
