using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Observability.Contracts.DTOs;

namespace NexusAI.Modules.Observability.Contracts.Queries;

public sealed record GetSystemHealthQuery() : IRequest<Result<SystemHealthDto>>;
public sealed record GetUsageMetricsQuery(string WorkspaceId, DateTime From, DateTime To) : IRequest<Result<UsageMetricsDto>>;
