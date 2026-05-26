# Architecture Decision Records — NexusAI Platform

This document compiles the key Architectural Decision Records (ADRs) for the NexusAI Platform, capturing the context, considered alternatives, and rationale behind major technical decisions.

---

## ADR-001: Modular Monolith over Microservices

**Status:** Accepted  
**Date:** 2024-01  
**Deciders:** Platform Architecture Team

### Context

NexusAI Platform needs to support multiple bounded contexts (Identity, KnowledgeBase, Embeddings, Conversation, AIOrchestration, PromptManagement, Observability). The team must decide on the primary decomposition strategy.

### Decision Drivers

- Team size: 3–6 engineers at inception
- Need for rapid iteration without distributed systems overhead
- Cross-module operations (e.g., RAG query touches Embeddings + KnowledgeBase + Conversation + AI) would require extensive distributed transaction management in microservices
- Portfolio goal: demonstrate advanced architectural patterns without unnecessary operational complexity

### Considered Alternatives

| Option | Pros | Cons |
|--------|------|------|
| **Microservices from Day 1** | Independent deployability, independent scaling | Massive operational overhead, distributed tracing required from day 1, hard to iterate, requires platform team |
| **Traditional Monolith** | Simple, fast to develop | No module boundaries, tends toward big ball of mud, hard to extract later |
| **Modular Monolith** ✅ | Module boundaries enforced by code, single deployment, easy cross-module calls, extractable to microservices | Requires discipline, single deployment unit |

### Decision

Adopt a **Modular Monolith** architecture with strict module boundaries enforced by:

1. **No direct namespace cross-referencing** between modules (enforced by NetArchTest)
2. **Module Facade pattern** — modules expose only `IModuleName` contract interfaces
3. **Domain Events via MediatR** for decoupled inter-module communication
4. **Separate assemblies per layer per module** — enables future extraction

### Consequences

- ✅ Can be evolved into microservices by extracting modules (with contract interfaces already in place)
- ✅ Simple local development — single docker-compose, single debugger session
- ✅ No distributed transaction complexity for RAG pipeline
- ⚠️ All modules must deploy together (mitigated by blue/green deployments)
- ⚠️ Requires architectural discipline to prevent coupling drift (mitigated by architecture tests)

### Microservices Extraction Strategy

When a module needs independent scaling or independent deployment, extraction path is:
1. Module already has `IModuleName` contract interface
2. Replace in-process `IModuleName` with HTTP/gRPC client implementing the same interface
3. Deploy module as standalone service
4. Route inter-module domain events through Redis Streams instead of MediatR

---

## ADR-002: Domain-Driven Design for Module Internals

**Status:** Accepted  
**Date:** 2024-01

### Context

The platform handles complex business logic: document lifecycle management, knowledge base indexing workflows, conversation state management, prompt template versioning, and multi-provider AI orchestration. We need a design pattern that makes this complexity manageable.

### Decision

Apply **Domain-Driven Design (DDD)** within each bounded context:

- **Aggregates** as consistency boundaries (KnowledgeBase, Document, Conversation, PromptTemplate)
- **Domain Events** published on aggregate state changes
- **Value Objects** for validated domain concepts (Email, KnowledgeBaseName, ChunkingConfiguration)
- **Repository pattern** at aggregate root boundaries
- **Domain Services** for operations that span aggregates within a context
- **Result<T>** pattern instead of exceptions for expected failures

### Why DDD Over Transaction Script / Active Record?

| Concern | Transaction Script | Active Record | DDD |
|---------|-------------------|---------------|-----|
| Business rule location | Scattered in services | Mixed with persistence | Encapsulated in domain |
| Testability | Requires DB | Requires DB | Pure in-memory unit tests |
| Invariant enforcement | Ad-hoc | Ad-hoc | Enforced by aggregate constructors |
| Cross-module isolation | None | None | Module boundaries enforced |
| Scaling complexity | Low | Low | Medium |

### Consequences

- ✅ Business rules testable as pure unit tests (no infrastructure required)
- ✅ Invariants enforced at the domain layer — impossible to create invalid aggregates
- ✅ Clear ownership of behavior — domain logic lives in the domain, not in controllers
- ⚠️ Higher upfront complexity than CRUD — justified by the platform's inherent complexity

---

## ADR-003: Dedicated Go Service for Streaming (NexusStream)

**Status:** Accepted  
**Date:** 2024-02

### Context

The platform requires:
1. **SSE streaming** of LLM token output to clients
2. **High-concurrency async job processing** (document ingestion, embedding generation)
3. **Semantic cache operations** with vector similarity calculations

ASP.NET Core can handle SSE and async processing, but the team evaluated whether a specialized service would provide measurable advantages.

### Decision

Implement **NexusStream** as a dedicated Go service for:
- `POST /v1/stream/completion` — Direct LLM completion streaming
- `POST /v1/stream/rag` — RAG pipeline with streaming answer
- `POST /v1/jobs/dispatch` — Async job dispatch to Redis Streams
- Semantic cache read/write with cosine similarity in Go

### Rationale

| Criterion | ASP.NET Core | Go (NexusStream) |
|-----------|-------------|-----------------|
| Goroutine concurrency model | Thread-pool based | Lightweight goroutines (2KB stack vs ~1MB) |
| Memory at 1000 concurrent SSE connections | ~1GB | ~100MB |
| Binary size (Docker image) | ~200MB | ~20MB (distroless) |
| Startup time | 2–5s | <100ms |
| SSE streaming primitives | Available but verbose | Simple, idiomatic |
| Redis Streams consumer | Available | Idiomatic with goroutines |
| Portfolio signal | Standard | Demonstrates polyglot architecture |

### Integration Pattern

NexusStream authenticates requests by **validating JWT tokens** using the same RS256 public key as the .NET API. It calls the .NET API via internal HTTP for business logic (knowledge base retrieval, conversation persistence) and handles only streaming/async concerns itself.

### Consequences

- ✅ ~10x memory efficiency for SSE connections
- ✅ Natural fit for Redis Streams consumer groups pattern
- ✅ Sub-100ms startup for fast horizontal scaling
- ✅ Strong portfolio differentiator (polyglot microservice)
- ⚠️ Adds a second language to maintain
- ⚠️ Requires cross-service contract discipline (mitigated by OpenAPI specs)

---

## ADR-004: MongoDB Atlas as Primary Store + Vector Database

**Status:** Accepted  
**Date:** 2024-02

### Context

The platform needs:
1. A document database for flexible, nested schemas (conversations, knowledge bases, documents)
2. **Vector search capability** for RAG semantic retrieval
3. A managed cloud solution to minimize operational overhead

Options evaluated: PostgreSQL + pgvector, MongoDB Atlas, Pinecone + PostgreSQL, Weaviate + MongoDB.

### Decision

Use **MongoDB Atlas** as the **single primary data store** including vector search via **Atlas Vector Search (HNSW index)**.

### Evaluation Matrix

| Criteria | PostgreSQL + pgvector | MongoDB + Atlas Vector Search | Pinecone + PostgreSQL |
|----------|-----------------------|------------------------------|----------------------|
| Operational complexity | Medium | Low (single managed service) | High (two services) |
| Vector search quality | Good (HNSW) | Excellent (HNSW, ANN) | Excellent |
| Hybrid search (text + vector) | Available | Native `$vectorSearch` pipeline | Requires external |
| Schema flexibility | Rigid (requires migrations) | Flexible (schemaless) | N/A |
| Free tier | Limited | M0 (512MB, good for dev) | Limited |
| Cost at scale | Low | Medium | High |
| .NET driver maturity | Excellent | Excellent | Limited |

### Atlas Vector Search Index Configuration

```json
{
  "mappings": {
    "dynamic": true,
    "fields": {
      "embedding": {
        "type": "knnVector",
        "dimensions": 1536,
        "similarity": "cosine"
      }
    }
  }
}
```

### Hybrid Search Strategy

Queries use a two-stage pipeline:
1. **Atlas Vector Search** — ANN retrieval with `$vectorSearch` (top-K candidates)
2. **BM25 full-text re-rank** — applied to top-K results to produce final ranking

This provides better recall than either approach alone, particularly for short queries and proper nouns.

### Consequences

- ✅ Single service for all persistence needs (operational simplicity)
- ✅ Native vector search with HNSW indexing (production-grade performance)
- ✅ Flexible document model matches the platform's varied data shapes
- ✅ Free M0 tier for development; Atlas free tier allows full feature testing
- ⚠️ Vendor lock-in to MongoDB Atlas for vector search
- ⚠️ Vector index requires Atlas M10+ tier in production (no self-hosted parity)
- **Mitigation**: Repository interfaces abstract MongoDB specifics; future migration to pgvector possible without domain changes
