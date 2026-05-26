# Development Roadmap — NexusAI Platform

## Overview

The roadmap is structured in 4 phases, progressing from a working MVP to a production-grade platform. Each phase builds on the previous and produces demonstrable, reviewable artifacts.

**Total estimated duration:** 12–16 weeks (solo developer, part-time portfolio project)

---

## Phase 1 — Foundation (Weeks 1–3)

**Goal:** Working application skeleton with authentication, module structure, and CI pipeline running.

### Milestone 1.1 — Project Scaffolding

- [ ] Create .NET solution with all module project structure (`dotnet new sln`, `dotnet new classlib`)
- [ ] Configure solution-level `.editorconfig`, `Directory.Build.props`, `Directory.Packages.props`
- [ ] Set up `NexusAI.SharedKernel` with base building blocks:
  - `AggregateRoot<TId>`, `Entity<TId>`, `ValueObject`
  - `Result<T>`, `Error`, `ErrorType`
  - `ICommand`, `IQuery`, `ICommandHandler`, `IQueryHandler`
  - `IDomainEvent`, `DomainException`
- [ ] Set up NetArchTest architecture tests project
- [ ] Configure `NexusAI.API` host with module registration pattern

**Definition of Done:** Solution builds, architecture tests pass (empty), `dotnet run` starts the API.

### Milestone 1.2 — Identity Module

- [ ] Implement `User` and `Workspace` aggregates with domain invariants
- [ ] Implement `Email` and `HashedPassword` value objects
- [ ] Implement `RegisterUser` and `LoginUser` command handlers
- [ ] Implement JWT token service (RS256, access + refresh tokens)
- [ ] Implement `UserRepository` with MongoDB
- [ ] Expose `/api/v1/auth/register`, `/api/v1/auth/login`, `/api/v1/auth/refresh` endpoints
- [ ] Write unit tests for domain logic (target: 95% coverage of Identity.Domain)
- [ ] Write integration test for registration + login flow

**Definition of Done:** Can register, login, receive JWT, use JWT to call authenticated endpoint.

### Milestone 1.3 — CI Pipeline

- [ ] GitHub Actions: CI workflow (build + unit tests + architecture tests)
- [ ] Docker: Multi-stage `Dockerfile.api` builds successfully
- [ ] Docker Compose: `docker-compose.yml` starts MongoDB + Redis + API
- [ ] `.env.example` documented with all required variables

**Definition of Done:** Every push to `main` triggers CI; green badge in README.

---

## Phase 2 — Knowledge Base & Embeddings (Weeks 4–7)

**Goal:** Can upload documents, generate embeddings, and perform vector search.

### Milestone 2.1 — Knowledge Base Module

- [ ] Implement `KnowledgeBase` and `Document` aggregates
- [ ] Implement `CreateKnowledgeBase`, `UploadDocument`, `ArchiveKnowledgeBase` commands
- [ ] Implement file storage service (local filesystem first, Azure Blob second)
- [ ] CRUD API endpoints for knowledge bases and documents
- [ ] Unit tests for all domain rules

### Milestone 2.2 — Embeddings Module

- [ ] Implement `EmbeddingChunk` aggregate and `ChunkId`/`EmbeddingVector` value objects
- [ ] Implement chunking strategies:
  - `RecursiveCharacterChunker` (priority 1)
  - `TokenAwareChunker` (priority 2)
- [ ] Implement `IEmbeddingProvider` interface
- [ ] Implement `OpenAIEmbeddingProvider` (text-embedding-3-small)
- [ ] Implement `OllamaEmbeddingProvider` (nomic-embed-text — free local)
- [ ] Configure MongoDB Atlas Vector Search index on `embeddings.chunks` collection
- [ ] Implement `VectorSearchQuery` handler using `$vectorSearch` pipeline

### Milestone 2.3 — Document Ingestion Pipeline

- [ ] Implement `DocumentUploadedEvent` handler in Embeddings module
- [ ] Async ingestion: upload → chunk → embed → store in MongoDB Atlas
- [ ] Implement `IngestDocumentCommandHandler` with retry logic
- [ ] Add `DocumentIndexedEvent` to update KnowledgeBase index status
- [ ] Integration test: upload document → wait for indexing → vector search returns results

**Definition of Done:** Can upload a PDF, wait for indexing, perform semantic search, get relevant chunks back.

---

## Phase 3 — RAG Pipeline & Conversations (Weeks 8–10)

**Goal:** Full RAG conversation flow working end-to-end via the API.

### Milestone 3.1 — Conversation Module

- [ ] Implement `Conversation` aggregate with `Message` entities
- [ ] Implement `CreateConversation`, `AddMessage` commands
- [ ] Conversation history management (sliding window for token budget)
- [ ] CRUD API endpoints

### Milestone 3.2 — AI Orchestration Module

- [ ] Implement `ILlmProvider` interface with:
  - `OpenAILlmProvider`
  - `AzureOpenAILlmProvider`
  - `OllamaLlmProvider` (local dev — free)
- [ ] Implement `RagPipeline`:
  1. Query expansion / HyDE
  2. Vector search (via IEmbeddingsModule)
  3. Context assembly with token budget management
  4. Prompt construction with system prompt + context + history
  5. LLM completion
  6. Citation extraction
- [ ] Implement semantic cache with cosine similarity (via Redis)
- [ ] Provider selection strategy (configurable per workspace)
- [ ] POST `/api/v1/conversations/{id}/messages` — synchronous RAG response

### Milestone 3.3 — NexusStream Go Service

- [ ] Bootstrap Go project: module, chi router, Viper config, graceful shutdown
- [ ] Implement `SSEWriter` abstraction
- [ ] Implement OpenAI streaming HTTP client
- [ ] `POST /v1/stream/rag` endpoint with SSE streaming
- [ ] JWT validation middleware (using .NET API's RS256 public key)
- [ ] Worker pool for async jobs
- [ ] Redis Streams consumer for job queue
- [ ] Unit tests for `SemanticCache`, `WorkerPool`, `SSEWriter`

**Definition of Done:** Can start a conversation, ask a question, get a streamed RAG answer with citations.

---

## Phase 4 — Production Hardening (Weeks 11–14)

**Goal:** Security, observability, performance, and deployment-ready infrastructure.

### Milestone 4.1 — Security Hardening

- [ ] Implement full RBAC middleware (Owner/Admin/Member/Viewer + AIEngineer/Developer roles)
- [ ] Workspace isolation enforcement on all queries
- [ ] Prompt injection sanitization pipeline (regex + structural delimiters + output monitoring)
- [ ] API key management for programmatic access (SHA-256 stored only)
- [ ] Rate limiting per workspace/user (Redis token bucket)
- [ ] Audit log collection for security events

### Milestone 4.2 — Observability

- [ ] OpenTelemetry instrumentation throughout .NET API
- [ ] Custom metrics: `NexusAIMetrics` class with all counters/histograms
- [ ] AI-enriched trace spans (model, token counts, cost, latency)
- [ ] Structured logging with Serilog (JSON output)
- [ ] Token usage tracking + cost calculation per workspace
- [ ] Prometheus scraping + Grafana dashboard provisioning
- [ ] Alerting rules (P95 latency, error rate, token budget burn)
- [ ] Health check endpoints: `/health/live`, `/health/ready`, `/health/startup`

### Milestone 4.3 — AI Evaluation & Testing

- [ ] Set up AI evaluation test project
- [ ] Implement `RagEvaluationService` (faithfulness + relevance + context recall)
- [ ] Create test knowledge base with known Q&A pairs
- [ ] Automate RAGAS-style metrics in CI (runs on `main` merge only)

### Milestone 4.4 — Infrastructure & Deployment

- [ ] Kubernetes manifests: Deployment, Service, HPA, ConfigMap, Secrets template
- [ ] Network policies between namespaces
- [ ] CD pipeline: staging auto-deploy on `main` push
- [ ] CD pipeline: production deploy with manual approval gate
- [ ] Smoke tests post-deployment
- [ ] `CONTRIBUTING.md` with development setup guide

---

## Backlog (Post-MVP Enhancements)

These items enhance the platform but are not required for the portfolio demonstration:

| Feature | Value | Effort |
|---------|-------|--------|
| Prompt Management UI — version history, A/B testing | High | Medium |
| Multi-modal support (image + PDF OCR via Vision API) | High | High |
| LLM fine-tuning job management | Medium | High |
| Self-RAG with iterative retrieval refinement | Medium | High |
| Agent framework with tool use (function calling) | High | High |
| Knowledge graph integration | Medium | High |
| GraphQL API alternative to REST | Low | Medium |
| Webhook notifications for async job completion | Medium | Low |
| Bring-your-own-model (ONNX inference) | Medium | High |
| Tenant billing and usage enforcement | Low | Medium |

---

## Implementation Priority Guide

When starting from scratch, follow this order:

```
1. SharedKernel building blocks          (enables everything else)
2. Identity Module + JWT                 (gates all other features)
3. MongoDB + Redis docker-compose setup  (required for integration tests)
4. KnowledgeBase Module domain           (core data model)
5. Embeddings Module + Vector Search     (core AI capability)
6. Document ingestion pipeline           (connects KB + Embeddings)
7. AIOrchestration Module — RAG          (core value proposition)
8. Conversation Module                   (UX wrapper around RAG)
9. NexusStream Go service — SSE          (streaming UX)
10. Observability instrumentation        (production readiness)
11. Security hardening                   (production readiness)
12. CI/CD pipelines + Kubernetes         (deployment readiness)
13. AI evaluation tests                  (quality assurance)
14. Frontend developer portal            (demo interface)
```

---

## Technology Checklist (Portfolio Coverage)

| Technology | Covered In | Phase |
|------------|-----------|-------|
| ASP.NET Core 9 | All modules | 1 |
| Domain-Driven Design | All domain layers | 1 |
| CQRS + MediatR | All modules | 1 |
| Modular Monolith | Architecture | 1 |
| MongoDB Atlas | Identity, KB, Embeddings | 2 |
| Atlas Vector Search | Embeddings | 2 |
| Redis (cache + pub/sub + streams) | AIOrchestration, NexusStream | 3 |
| Go 1.23 | NexusStream | 3 |
| SSE Streaming | NexusStream | 3 |
| OpenAI / Azure OpenAI | AIOrchestration | 3 |
| RAG Pipeline | AIOrchestration | 3 |
| Semantic Cache | AIOrchestration + NexusStream | 3 |
| OpenTelemetry | API + Stream | 4 |
| Prometheus + Grafana | Observability | 4 |
| Distributed Tracing (Jaeger) | Observability | 4 |
| JWT + RS256 | Identity | 1 |
| RBAC | Security | 4 |
| Prompt Injection Defense | Security | 4 |
| Testcontainers | Integration Tests | 2 |
| NetArchTest | Architecture Tests | 1 |
| Docker + Compose | DevOps | 1 |
| Kubernetes + HPA | DevOps | 4 |
| GitHub Actions CI/CD | DevOps | 1/4 |
| Next.js 14 | Frontend | 4 |
