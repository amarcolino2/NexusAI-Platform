# Modular Monolith Design — NexusAI Platform

## Table of Contents

1. [Architecture Philosophy](#1-architecture-philosophy)
2. [Module Boundaries](#2-module-boundaries)
3. [Internal Communication](#3-internal-communication)
4. [Module Interface Contracts](#4-module-interface-contracts)
5. [Dependency Rules](#5-dependency-rules)
6. [Event Bus Architecture](#6-event-bus-architecture)
7. [Shared Kernel](#7-shared-kernel)
8. [Building Blocks](#8-building-blocks)
9. [Future Microservices Extraction Strategy](#9-future-microservices-extraction-strategy)

---

## 1. Architecture Philosophy

NexusAI Platform is built as a **Modular Monolith** — a single deployable unit composed of strongly bounded modules with explicit contracts between them.

### Why Modular Monolith?

| Concern | Microservices | Modular Monolith (NexusAI Choice) |
|---------|---------------|-----------------------------------|
| Operational complexity | High (service mesh, k8s per service) | Low (single deployment unit) |
| Development velocity | Low initially (distributed system overhead) | High (single codebase, easy debugging) |
| Module isolation | Enforced by network boundary | Enforced by code boundaries + tests |
| Data consistency | Complex (saga patterns, distributed TX) | Simple (ACID within single DB) |
| Observability | Complex (distributed tracing required) | Simpler (in-process correlation) |
| Future scalability | Native horizontal scaling | Extract to microservices when needed |
| Team size fit | Large teams (20+ engineers/module) | Small-medium teams (2–10 engineers) |

**The key insight**: The *boundaries* of a Modular Monolith must be as strict as microservices. The difference is deployment, not design.

### Non-Negotiable Module Rules

1. **No direct cross-module database queries** — Each module owns its data
2. **No direct service-to-service method calls across module boundaries** — Communicate via contracts (module facade interfaces)
3. **No shared mutable state** — Modules share only immutable contracts (DTOs, events)
4. **Internal events are the preferred cross-module communication mechanism**
5. **Each module can be extracted to a microservice with minimal code changes**

---

## 2. Module Boundaries

### Module Map

```
NexusAI.Api (Host)
├── NexusAI.Modules.Identity
│   ├── Identity.Domain
│   ├── Identity.Application
│   ├── Identity.Infrastructure
│   └── Identity.Contracts  ← public API
│
├── NexusAI.Modules.KnowledgeBase
│   ├── KnowledgeBase.Domain
│   ├── KnowledgeBase.Application
│   ├── KnowledgeBase.Infrastructure
│   └── KnowledgeBase.Contracts  ← public API
│
├── NexusAI.Modules.Embeddings
│   ├── Embeddings.Domain
│   ├── Embeddings.Application
│   ├── Embeddings.Infrastructure
│   └── Embeddings.Contracts  ← public API
│
├── NexusAI.Modules.Conversation
│   ├── Conversation.Domain
│   ├── Conversation.Application
│   ├── Conversation.Infrastructure
│   └── Conversation.Contracts  ← public API
│
├── NexusAI.Modules.AIOrchestration
│   ├── AIOrchestration.Domain
│   ├── AIOrchestration.Application
│   ├── AIOrchestration.Infrastructure
│   └── AIOrchestration.Contracts  ← public API
│
├── NexusAI.Modules.PromptManagement
│   ├── PromptManagement.Domain
│   ├── PromptManagement.Application
│   ├── PromptManagement.Infrastructure
│   └── PromptManagement.Contracts  ← public API
│
├── NexusAI.Modules.Observability
│   ├── Observability.Domain
│   ├── Observability.Application
│   ├── Observability.Infrastructure
│   └── Observability.Contracts  ← public API
│
├── NexusAI.SharedKernel          ← shared primitives (no business logic)
└── NexusAI.BuildingBlocks        ← infrastructure abstractions
```

### Module Internal Layers (Clean Architecture)

Each module follows a strict Clean Architecture:

```
Module.Domain           ← Pure domain: Aggregates, Entities, Value Objects, Domain Events, Repository Interfaces
    ↑ depends on nothing
Module.Application      ← Use cases: Commands, Queries, Event Handlers, DTOs, Application Services
    ↑ depends on Domain
Module.Infrastructure   ← Data access, external services, repositories, message publishing
    ↑ depends on Application + Domain
Module.Contracts        ← Public DTOs and interfaces exposed to other modules
    ↑ depends on nothing (no circular dependencies)
```

---

## 3. Internal Communication

### Communication Patterns

NexusAI uses **three communication patterns** between modules:

#### Pattern 1: Module Facade (Synchronous, In-Process)

For operations where the calling module needs an immediate result:

```csharp
// In AIOrchestration.Application
public class RunRagPipelineCommandHandler
{
    private readonly IKnowledgeBaseModule _knowledgeBaseModule; // Facade interface

    public async Task<RagResult> Handle(RunRagPipelineCommand command, CancellationToken ct)
    {
        // Ask Knowledge Base module for configuration
        var kbConfig = await _knowledgeBaseModule.GetConfigurationAsync(command.KnowledgeBaseId, ct);
        // ... pipeline logic
    }
}

// In KnowledgeBase.Contracts (public API)
public interface IKnowledgeBaseModule
{
    Task<KnowledgeBaseConfigDto?> GetConfigurationAsync(Guid knowledgeBaseId, CancellationToken ct);
    Task<bool> ExistsAsync(Guid knowledgeBaseId, CancellationToken ct);
}

// In KnowledgeBase.Application (implementation)
internal class KnowledgeBaseModuleFacade : IKnowledgeBaseModule
{
    // ...implementation
}
```

#### Pattern 2: Domain Events (Asynchronous, In-Process)

For decoupled reactions to domain state changes:

```csharp
// Publishing (in KnowledgeBase.Application)
public class ProcessDocumentCommandHandler
{
    private readonly IEventBus _eventBus;

    public async Task Handle(ProcessDocumentCommand cmd, CancellationToken ct)
    {
        // ... process document
        await _eventBus.PublishAsync(new DocumentIndexedEvent
        {
            DocumentId = document.Id,
            KnowledgeBaseId = document.KnowledgeBaseId,
            ChunkCount = chunks.Count,
            TokensUsed = tokensUsed
        }, ct);
    }
}

// Subscribing (in Embeddings.Application)
public class DocumentIndexedEventHandler : IEventHandler<DocumentIndexedEvent>
{
    public async Task Handle(DocumentIndexedEvent evt, CancellationToken ct)
    {
        // Schedule embedding generation for new chunks
    }
}
```

#### Pattern 3: Background Jobs via Redis Streams (Async, Durable)

For long-running operations that must survive restarts:

```csharp
// Publish to Redis Stream
await _streamPublisher.PublishAsync("nexusai:jobs:embedding", new EmbeddingJobMessage
{
    CollectionId = collection.Id,
    ChunkIds = chunks.Select(c => c.Id).ToArray(),
    ModelName = config.EmbeddingModel
});

// Worker consumes from Redis Stream (Embeddings.Infrastructure)
public class EmbeddingJobWorker : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _streamConsumer.ConsumeAsync("nexusai:jobs:embedding", stoppingToken))
        {
            await _embeddingService.ProcessJobAsync(message);
        }
    }
}
```

---

## 4. Module Interface Contracts

### Contract Design Rules

1. All contracts are defined in `Module.Contracts` project
2. Contracts contain only **DTOs** (plain records/classes) and **interfaces**
3. Contracts have **no dependencies** on other modules or frameworks
4. Contracts are **versioned** via namespaces (e.g., `NexusAI.Modules.KnowledgeBase.Contracts.V1`)

### Contract Examples

```csharp
// NexusAI.Modules.Identity.Contracts

public interface IIdentityModule
{
    Task<UserContextDto?> GetUserContextAsync(Guid userId, CancellationToken ct);
    Task<bool> ValidateApiKeyAsync(string apiKey, CancellationToken ct);
    Task<WorkspaceQuotaDto> GetWorkspaceQuotaAsync(Guid workspaceId, CancellationToken ct);
}

public record UserContextDto(
    Guid UserId,
    string Email,
    Guid WorkspaceId,
    string WorkspaceSlug,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions
);

public record WorkspaceQuotaDto(
    Guid WorkspaceId,
    long MonthlyTokenBudget,
    long TokensUsedThisMonth,
    int DocumentLimit,
    int CurrentDocumentCount
);
```

```csharp
// NexusAI.Modules.Embeddings.Contracts

public interface IEmbeddingsModule
{
    Task<VectorSearchResultDto> SearchAsync(VectorSearchRequestDto request, CancellationToken ct);
    Task<EmbeddingDto> GenerateSingleEmbeddingAsync(string text, string modelName, CancellationToken ct);
}

public record VectorSearchRequestDto(
    Guid KnowledgeBaseId,
    float[] QueryVector,
    int TopK,
    float MinScore,
    Dictionary<string, string>? MetadataFilter
);

public record VectorSearchResultDto(
    IReadOnlyList<SearchHitDto> Hits,
    TimeSpan SearchLatency
);

public record SearchHitDto(
    Guid ChunkId,
    Guid DocumentId,
    string DocumentName,
    string Content,
    float Score,
    int SequenceIndex,
    Dictionary<string, string> Metadata
);
```

---

## 5. Dependency Rules

### Allowed Dependencies

```
Module A → Module B: Only through Module B's Contracts interface
Module → SharedKernel: Always allowed
Module → BuildingBlocks: Always (infrastructure abstractions only)
SharedKernel → anything: NEVER (SharedKernel has no dependencies)
```

### Forbidden Dependencies

```
Module.Domain → Module.Application: NEVER
Module.Domain → Module.Infrastructure: NEVER
ModuleA.Domain → ModuleB.Domain: NEVER (use contracts)
ModuleA.Application → ModuleB.Application: NEVER (use contracts)
ModuleA.Infrastructure → ModuleB.Infrastructure: NEVER
```

### Enforcement

Architecture tests using `NetArchTest` or `ArchUnitNET` enforce these rules in CI:

```csharp
[Fact]
public void DomainLayer_ShouldNot_HaveDependencyOn_ApplicationLayer()
{
    var result = Types
        .InAssembly(typeof(KnowledgeBaseDomainAssemblyMarker).Assembly)
        .ShouldNot()
        .HaveDependencyOn("NexusAI.Modules.KnowledgeBase.Application")
        .GetResult();

    result.IsSuccessful.Should().BeTrue();
}

[Fact]
public void ModuleA_ShouldNot_DirectlyReference_ModuleB_InternalTypes()
{
    var result = Types
        .InAssembly(typeof(AIOrchestrationDomainAssemblyMarker).Assembly)
        .ShouldNot()
        .HaveDependencyOn("NexusAI.Modules.KnowledgeBase.Domain")
        .And()
        .HaveDependencyOn("NexusAI.Modules.KnowledgeBase.Application")
        .GetResult();

    result.IsSuccessful.Should().BeTrue();
}
```

---

## 6. Event Bus Architecture

### In-Process Event Bus

The internal event bus is implemented using **MediatR** for synchronous in-process handling, with **Redis Streams** for durable async processing.

```csharp
// Building Blocks: IEventBus abstraction
public interface IEventBus
{
    Task PublishAsync<TEvent>(TEvent @event, CancellationToken ct = default)
        where TEvent : IDomainEvent;

    Task PublishAsync<TEvent>(TEvent @event, EventPublishOptions options, CancellationToken ct = default)
        where TEvent : IDomainEvent;
}

// EventPublishOptions
public record EventPublishOptions(
    bool Durable = false,           // If true, persisted to Redis Streams
    string? StreamName = null,      // Override default stream name
    TimeSpan? Delay = null          // Scheduled publishing
);
```

### Event Flow

```
Command Handler
    │
    ├── Publishes IDomainEvent via IEventBus
    │
    ├── [In-process handlers via MediatR]
    │   └── Executes synchronously within same transaction
    │
    └── [Durable handlers via Redis Streams]
        └── Message written to Redis Stream
            └── Background Worker consumes and processes
                └── Acknowledgment on success (at-least-once delivery)
```

### Outbox Pattern

For critical domain events requiring guaranteed delivery:

```csharp
// All critical events are written to an Outbox collection in MongoDB
// A background job polls the Outbox and publishes to Redis Streams
// This ensures events are not lost even if Redis is temporarily unavailable

public class OutboxProcessor : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var pendingEvents = await _outboxRepository.GetPendingAsync(batchSize: 50);
            foreach (var outboxEntry in pendingEvents)
            {
                await _redisStreamPublisher.PublishAsync(outboxEntry);
                await _outboxRepository.MarkProcessedAsync(outboxEntry.Id);
            }
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }
}
```

---

## 7. Shared Kernel

The Shared Kernel contains **primitives shared across all modules** with no business logic.

### Contents

```
NexusAI.SharedKernel/
├── Primitives/
│   ├── Entity.cs               — Base entity with Id and domain events collection
│   ├── AggregateRoot.cs        — Base aggregate with event raising methods
│   ├── ValueObject.cs          — Base value object with structural equality
│   ├── IDomainEvent.cs         — Marker interface for domain events
│   └── IEntityId.cs            — Typed ID interface
├── Results/
│   ├── Result.cs               — Railway-oriented Result<T>
│   ├── Result.TValue.cs        — Generic result type
│   └── Error.cs                — Structured error type (Code, Message, Type)
├── Guards/
│   └── Guard.cs                — Input validation guards (Guard.NotNull, Guard.NotEmpty, etc.)
├── Pagination/
│   ├── PagedResult.cs          — Generic paged result
│   └── PaginationRequest.cs    — Page, PageSize, SortBy, SortDirection
└── TimeProvider/
    └── IDateTimeProvider.cs    — Abstraction for testable DateTime
```

### Core Primitives

```csharp
// Entity base class
public abstract class Entity<TId> where TId : notnull
{
    public TId Id { get; protected init; }
    private readonly List<IDomainEvent> _domainEvents = new();
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void RaiseDomainEvent(IDomainEvent @event) => _domainEvents.Add(@event);
    public void ClearDomainEvents() => _domainEvents.Clear();
}

// Aggregate Root
public abstract class AggregateRoot<TId> : Entity<TId> where TId : notnull
{
    public uint Version { get; private set; }
    protected void IncrementVersion() => Version++;
}

// Value Object
public abstract class ValueObject
{
    protected abstract IEnumerable<object> GetEqualityComponents();

    public override bool Equals(object? obj)
    {
        if (obj is not ValueObject other) return false;
        return GetEqualityComponents().SequenceEqual(other.GetEqualityComponents());
    }

    public override int GetHashCode() =>
        GetEqualityComponents().Aggregate(0, HashCode.Combine);
}

// Result type
public record Result<T>
{
    public bool IsSuccess { get; init; }
    public bool IsFailure => !IsSuccess;
    public T? Value { get; init; }
    public Error? Error { get; init; }

    public static Result<T> Success(T value) => new() { IsSuccess = true, Value = value };
    public static Result<T> Failure(Error error) => new() { IsSuccess = false, Error = error };
}

public record Error(string Code, string Message, ErrorType Type = ErrorType.Failure)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.None);
    public static Error NotFound(string message) => new("NOT_FOUND", message, ErrorType.NotFound);
    public static Error Validation(string message) => new("VALIDATION", message, ErrorType.Validation);
    public static Error Unauthorized(string message) => new("UNAUTHORIZED", message, ErrorType.Authorization);
    public static Error Conflict(string message) => new("CONFLICT", message, ErrorType.Conflict);
}
```

---

## 8. Building Blocks

Building Blocks provide **reusable infrastructure abstractions** used across modules.

```
NexusAI.BuildingBlocks/
├── CQRS/
│   ├── ICommand.cs             — Marker interface for commands
│   ├── IQuery.cs               — Marker interface for queries
│   ├── ICommandHandler.cs      — Command handler interface
│   ├── IQueryHandler.cs        — Query handler interface
│   └── Dispatcher.cs           — Thin wrapper over MediatR
├── Messaging/
│   ├── IEventBus.cs            — Async event publishing
│   ├── IEventHandler.cs        — Event handler interface
│   ├── RedisStreamPublisher.cs — Redis Streams implementation
│   └── OutboxPublisher.cs      — Outbox pattern implementation
├── Persistence/
│   ├── IUnitOfWork.cs          — Unit of work abstraction
│   ├── MongoDbContext.cs       — Shared MongoDB context setup
│   └── IRepository.cs          — Generic repository interface
├── Caching/
│   ├── ICacheService.cs        — Generic cache abstraction
│   ├── ISemanticCache.cs       — Vector-similarity cache interface
│   └── RedisCacheService.cs    — Redis implementation
├── AI/
│   ├── ILlmProvider.cs         — LLM provider abstraction
│   ├── IEmbeddingProvider.cs   — Embedding provider abstraction
│   ├── LlmRequest.cs           — Provider-agnostic request model
│   ├── LlmResponse.cs          — Provider-agnostic response model
│   └── TokenUsage.cs           — Token usage tracking model
├── Http/
│   ├── ApiResponse.cs          — Standardized API response envelope
│   └── ProblemDetailsFactory.cs — RFC 7807 problem details
└── Observability/
    ├── IActivitySource.cs      — OpenTelemetry activity source wrapper
    └── MetricNames.cs          — Centralized metric name constants
```

---

## 9. Future Microservices Extraction Strategy

### Extraction Criteria

A module should be extracted to a microservice when it meets **two or more** of these criteria:

1. **Independent scaling requirement** — The module has significantly different load characteristics from the host
2. **Independent deployment requirement** — The module needs to be deployed independently (different release cycles)
3. **Technology divergence** — The module benefits from a different technology stack
4. **Team ownership** — A dedicated team owns the module exclusively
5. **Resilience isolation** — A failure in this module must not affect other modules

### Extraction Priority (Recommended Order)

#### Phase 1: Extract AI Orchestration Module
**Rationale**: Highest resource consumption; needs independent scaling; already has clear contract boundaries.

**Steps**:
1. The `AIOrchestration.Contracts` interface is already defined
2. Create a new service project (`nexusai-orchestration-service`) 
3. Implement the contracts as gRPC service calls
4. Replace in-process `IKnowledgeBaseModule` calls with gRPC/HTTP client
5. Replace in-process domain events with Redis Streams messages
6. Update the host's DI registration to use HTTP/gRPC clients

#### Phase 2: Extract Embeddings Module
**Rationale**: CPU/memory intensive; benefits from GPU-accelerated hardware; independent scaling.

**Steps**: Similar to Phase 1. Main complexity is replacing in-process vector search calls.

#### Phase 3: Extract Identity Module
**Rationale**: Can become a shared auth service for future microservices. Can be replaced by managed identity service (Keycloak, Auth0).

**Steps**: Becomes an OAuth2/OIDC provider; other services validate JWTs locally.

#### Phase 4: Extract Conversation Module
**Rationale**: Stateful real-time sessions benefit from dedicated WebSocket/SignalR infrastructure.

### Extraction Checklist (per module)

```markdown
- [ ] Module Contracts are fully defined with no leakage
- [ ] All cross-module calls go through the Contracts interface
- [ ] All cross-module events use the event bus (not direct calls)
- [ ] No shared database transactions with other modules
- [ ] Module has its own database collection namespace
- [ ] Module has independent configuration section
- [ ] Module has health check endpoint
- [ ] Module has its own set of integration tests
- [ ] Architecture fitness functions pass for this module
```

### Anti-Patterns to Avoid During Extraction

❌ **Distributed Monolith** — Extracting services but keeping synchronous HTTP calls for every operation
❌ **Chatty Services** — Services that make dozens of network calls per request
❌ **Shared Database** — Multiple services reading/writing the same collection
❌ **Premature Extraction** — Extracting before the module boundary is stable and well-tested
