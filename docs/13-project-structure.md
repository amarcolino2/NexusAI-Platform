# Project Structure — NexusAI Platform

Complete annotated directory tree for the entire NexusAI Platform workspace.

```
NexusAI Platform/
│
├── README.md                          # Project overview, quick start, tech stack
├── NexusAI.sln                        # .NET solution file
├── .env.example                       # Environment variable reference (copy to .env)
├── .editorconfig                      # Code style configuration
├── .gitignore
├── CONTRIBUTING.md
│
├── docs/                              # 📚 All architecture and design documentation
│   ├── 01-product-vision.md
│   ├── 02-domain-design.md
│   ├── 03-modular-monolith-design.md
│   ├── 04-system-architecture.md
│   ├── 05-data-architecture.md
│   ├── 06-ai-rag-architecture.md
│   ├── 07-go-service-design.md
│   ├── 08-security.md
│   ├── 09-observability.md
│   ├── 10-test-strategy.md
│   ├── 11-devops.md
│   ├── 12-architecture-decisions.md
│   ├── 13-project-structure.md        # This file
│   └── 14-development-roadmap.md
│
├── src/                               # 🔷 .NET Source Code (Modular Monolith Host)
│   │
│   ├── NexusAI.API/                   # API Host — entry point, DI composition root
│   │   ├── NexusAI.API.csproj
│   │   ├── Program.cs                 # Application bootstrap
│   │   ├── appsettings.json
│   │   ├── appsettings.Development.json
│   │   ├── Controllers/               # Thin controllers — delegate to modules
│   │   │   ├── AuthController.cs
│   │   │   ├── KnowledgeBasesController.cs
│   │   │   ├── DocumentsController.cs
│   │   │   ├── ConversationsController.cs
│   │   │   └── PromptsController.cs
│   │   ├── Middleware/
│   │   │   ├── ExceptionHandlingMiddleware.cs
│   │   │   ├── RequestLoggingMiddleware.cs
│   │   │   └── RateLimitingMiddleware.cs
│   │   └── Extensions/
│   │       ├── ServiceCollectionExtensions.cs   # Module registration
│   │       └── WebApplicationExtensions.cs
│   │
│   ├── NexusAI.SharedKernel/          # 🔷 Shared building blocks (no business logic)
│   │   ├── NexusAI.SharedKernel.csproj
│   │   ├── Domain/
│   │   │   ├── AggregateRoot.cs
│   │   │   ├── Entity.cs
│   │   │   ├── ValueObject.cs
│   │   │   ├── IDomainEvent.cs
│   │   │   └── DomainException.cs
│   │   ├── Application/
│   │   │   ├── ICommandHandler.cs
│   │   │   ├── IQueryHandler.cs
│   │   │   ├── ICommand.cs
│   │   │   ├── IQuery.cs
│   │   │   └── Result.cs              # Result<T> / Error monad
│   │   ├── Infrastructure/
│   │   │   ├── IDateTimeProvider.cs
│   │   │   ├── IEventBus.cs
│   │   │   └── IUnitOfWork.cs
│   │   └── Observability/
│   │       ├── NexusAIMetrics.cs      # Custom OTel metrics
│   │       └── ActivityExtensions.cs
│   │
│   ├── NexusAI.Modules.Identity/      # 🔷 Identity & Auth Module
│   │   ├── NexusAI.Modules.Identity.Contracts/
│   │   │   ├── IIdentityModule.cs     # Public facade interface
│   │   │   └── DTOs/
│   │   │       ├── UserDto.cs
│   │   │       └── WorkspaceDto.cs
│   │   ├── NexusAI.Modules.Identity.Domain/
│   │   │   ├── Aggregates/
│   │   │   │   ├── User.cs
│   │   │   │   └── Workspace.cs
│   │   │   ├── ValueObjects/
│   │   │   │   ├── Email.cs
│   │   │   │   ├── HashedPassword.cs
│   │   │   │   └── WorkspaceName.cs
│   │   │   ├── Events/
│   │   │   │   ├── UserRegisteredEvent.cs
│   │   │   │   └── WorkspaceCreatedEvent.cs
│   │   │   └── Repositories/
│   │   │       ├── IUserRepository.cs
│   │   │       └── IWorkspaceRepository.cs
│   │   ├── NexusAI.Modules.Identity.Application/
│   │   │   ├── Commands/
│   │   │   │   ├── RegisterUser/
│   │   │   │   │   ├── RegisterUserCommand.cs
│   │   │   │   │   └── RegisterUserCommandHandler.cs
│   │   │   │   └── LoginUser/
│   │   │   │       ├── LoginUserCommand.cs
│   │   │   │       └── LoginUserCommandHandler.cs
│   │   │   └── Queries/
│   │   │       └── GetUserProfile/
│   │   │           ├── GetUserProfileQuery.cs
│   │   │           └── GetUserProfileQueryHandler.cs
│   │   └── NexusAI.Modules.Identity.Infrastructure/
│   │       ├── Persistence/
│   │       │   ├── UserRepository.cs
│   │       │   └── WorkspaceRepository.cs
│   │       ├── Auth/
│   │       │   ├── JwtTokenService.cs
│   │       │   └── PasswordHasher.cs
│   │       └── IdentityModule.cs      # IIdentityModule implementation
│   │
│   ├── NexusAI.Modules.KnowledgeBase/ # 🔷 Knowledge Base Module
│   │   ├── NexusAI.Modules.KnowledgeBase.Contracts/
│   │   ├── NexusAI.Modules.KnowledgeBase.Domain/
│   │   │   ├── Aggregates/
│   │   │   │   ├── KnowledgeBase.cs
│   │   │   │   └── Document.cs
│   │   │   ├── ValueObjects/
│   │   │   │   ├── KnowledgeBaseId.cs
│   │   │   │   ├── DocumentId.cs
│   │   │   │   └── ChunkingConfiguration.cs
│   │   │   ├── Events/
│   │   │   │   ├── KnowledgeBaseCreatedEvent.cs
│   │   │   │   ├── DocumentUploadedEvent.cs
│   │   │   │   └── DocumentIndexedEvent.cs
│   │   │   └── Repositories/
│   │   │       ├── IKnowledgeBaseRepository.cs
│   │   │       └── IDocumentRepository.cs
│   │   ├── NexusAI.Modules.KnowledgeBase.Application/
│   │   │   ├── Commands/
│   │   │   │   ├── CreateKnowledgeBase/
│   │   │   │   ├── UploadDocument/
│   │   │   │   ├── ArchiveKnowledgeBase/
│   │   │   │   └── DeleteDocument/
│   │   │   └── Queries/
│   │   │       ├── GetKnowledgeBase/
│   │   │       ├── ListKnowledgeBases/
│   │   │       └── SearchDocuments/
│   │   └── NexusAI.Modules.KnowledgeBase.Infrastructure/
│   │       ├── Persistence/
│   │       │   ├── KnowledgeBaseRepository.cs
│   │       │   └── DocumentRepository.cs
│   │       ├── Storage/
│   │       │   ├── IStorageService.cs
│   │       │   ├── LocalStorageService.cs
│   │       │   └── AzureBlobStorageService.cs
│   │       └── KnowledgeBaseModule.cs
│   │
│   ├── NexusAI.Modules.Embeddings/    # 🔷 Embeddings Module
│   │   ├── NexusAI.Modules.Embeddings.Contracts/
│   │   ├── NexusAI.Modules.Embeddings.Domain/
│   │   │   ├── Aggregates/
│   │   │   │   └── EmbeddingChunk.cs
│   │   │   ├── ValueObjects/
│   │   │   │   ├── ChunkId.cs
│   │   │   │   └── EmbeddingVector.cs
│   │   │   └── Repositories/
│   │   │       └── IChunkRepository.cs
│   │   ├── NexusAI.Modules.Embeddings.Application/
│   │   │   ├── Commands/
│   │   │   │   ├── IngestDocument/
│   │   │   │   │   ├── IngestDocumentCommand.cs
│   │   │   │   │   └── IngestDocumentCommandHandler.cs
│   │   │   │   └── DeleteDocumentChunks/
│   │   │   ├── Queries/
│   │   │   │   └── VectorSearch/
│   │   │   │       ├── VectorSearchQuery.cs
│   │   │   │       └── VectorSearchQueryHandler.cs
│   │   │   └── Chunking/
│   │   │       ├── IChunkingStrategy.cs
│   │   │       ├── RecursiveCharacterChunker.cs
│   │   │       ├── SemanticChunker.cs
│   │   │       └── TokenAwareChunker.cs
│   │   └── NexusAI.Modules.Embeddings.Infrastructure/
│   │       ├── Persistence/
│   │       │   └── ChunkRepository.cs   # Atlas Vector Search
│   │       ├── Providers/
│   │       │   ├── IEmbeddingProvider.cs
│   │       │   ├── OpenAIEmbeddingProvider.cs
│   │       │   └── OllamaEmbeddingProvider.cs
│   │       └── EmbeddingsModule.cs
│   │
│   ├── NexusAI.Modules.Conversation/  # 🔷 Conversation Module
│   │   ├── NexusAI.Modules.Conversation.Contracts/
│   │   ├── NexusAI.Modules.Conversation.Domain/
│   │   │   ├── Aggregates/
│   │   │   │   └── Conversation.cs
│   │   │   ├── Entities/
│   │   │   │   └── Message.cs
│   │   │   ├── ValueObjects/
│   │   │   │   ├── ConversationId.cs
│   │   │   │   └── MessageContent.cs
│   │   │   └── Repositories/
│   │   │       └── IConversationRepository.cs
│   │   ├── NexusAI.Modules.Conversation.Application/
│   │   │   ├── Commands/
│   │   │   │   ├── CreateConversation/
│   │   │   │   └── AddMessage/
│   │   │   └── Queries/
│   │   │       ├── GetConversation/
│   │   │       └── ListConversations/
│   │   └── NexusAI.Modules.Conversation.Infrastructure/
│   │
│   ├── NexusAI.Modules.AIOrchestration/ # 🔷 AI Orchestration Module
│   │   ├── NexusAI.Modules.AIOrchestration.Contracts/
│   │   ├── NexusAI.Modules.AIOrchestration.Domain/
│   │   │   ├── Aggregates/
│   │   │   │   └── AIJob.cs
│   │   │   └── Services/
│   │   │       └── ContextAssembler.cs
│   │   ├── NexusAI.Modules.AIOrchestration.Application/
│   │   │   ├── Pipelines/
│   │   │   │   ├── RagPipeline.cs
│   │   │   │   └── DirectCompletionPipeline.cs
│   │   │   └── Providers/
│   │   │       ├── ILlmProvider.cs
│   │   │       ├── OpenAILlmProvider.cs
│   │   │       ├── AzureOpenAILlmProvider.cs
│   │   │       └── OllamaLlmProvider.cs
│   │   └── NexusAI.Modules.AIOrchestration.Infrastructure/
│   │
│   ├── NexusAI.Modules.PromptManagement/ # 🔷 Prompt Management Module
│   │   ├── NexusAI.Modules.PromptManagement.Contracts/
│   │   ├── NexusAI.Modules.PromptManagement.Domain/
│   │   │   ├── Aggregates/
│   │   │   │   └── PromptTemplate.cs
│   │   │   └── ValueObjects/
│   │   │       ├── TemplateId.cs
│   │   │       └── TemplateBody.cs
│   │   ├── NexusAI.Modules.PromptManagement.Application/
│   │   └── NexusAI.Modules.PromptManagement.Infrastructure/
│   │
│   └── NexusAI.Modules.Observability/ # 🔷 Observability Module
│       ├── NexusAI.Modules.Observability.Contracts/
│       ├── NexusAI.Modules.Observability.Application/
│       │   └── Queries/
│       │       ├── GetTokenUsage/
│       │       └── GetCostReport/
│       └── NexusAI.Modules.Observability.Infrastructure/
│           └── Persistence/
│               └── TokenUsageRepository.cs
│
├── services/                          # 🟦 Polyglot Services
│   └── nexus-stream/                  # Go SSE & Streaming Service
│       ├── go.mod
│       ├── go.sum
│       ├── cmd/
│       │   └── server/
│       │       └── main.go            # Entry point
│       ├── internal/
│       │   ├── config/
│       │   │   └── config.go          # Viper-based config
│       │   ├── server/
│       │   │   ├── server.go          # Chi router setup
│       │   │   └── middleware.go      # Auth, logging, recovery
│       │   ├── handlers/
│       │   │   ├── stream_handler.go  # SSE completion handlers
│       │   │   └── job_handler.go     # Job dispatch handlers
│       │   ├── streaming/
│       │   │   ├── sse_writer.go      # SSE writer abstraction
│       │   │   └── openai_client.go   # OpenAI streaming client
│       │   ├── jobs/
│       │   │   ├── worker_pool.go     # Goroutine worker pool
│       │   │   └── redis_consumer.go  # Redis Streams consumer
│       │   ├── cache/
│       │   │   └── semantic_cache.go  # Cosine similarity cache
│       │   └── observability/
│       │       └── otel.go            # OpenTelemetry setup
│       └── Dockerfile
│
├── tests/                             # 🧪 Test Projects
│   ├── unit/
│   │   ├── NexusAI.Modules.Identity.Domain.Tests/
│   │   ├── NexusAI.Modules.KnowledgeBase.Domain.Tests/
│   │   ├── NexusAI.Modules.Embeddings.Domain.Tests/
│   │   ├── NexusAI.Modules.Conversation.Domain.Tests/
│   │   └── NexusAI.Modules.AIOrchestration.Application.Tests/
│   ├── integration/
│   │   ├── NexusAI.Integration.Tests/
│   │   │   ├── Fixtures/
│   │   │   │   ├── IntegrationTestFixture.cs   # Testcontainers setup
│   │   │   │   └── MockProviders.cs
│   │   │   ├── KnowledgeBase/
│   │   │   ├── Conversation/
│   │   │   └── Auth/
│   ├── architecture/
│   │   └── NexusAI.Architecture.Tests/
│   │       └── ModuleArchitectureTests.cs
│   ├── ai-evaluation/
│   │   └── NexusAI.AIEvaluation.Tests/
│   │       ├── RagPipelineEvaluationTests.cs
│   │       └── EmbeddingConsistencyTests.cs
│   └── performance/
│       ├── rag-pipeline.js             # k6 load test
│       └── streaming.js                # k6 SSE load test
│
├── frontend/                          # 🌐 Next.js Developer Portal
│   ├── package.json
│   ├── next.config.js
│   ├── tsconfig.json
│   ├── src/
│   │   ├── app/                       # App Router
│   │   │   ├── layout.tsx
│   │   │   ├── page.tsx               # Landing / Dashboard
│   │   │   ├── (auth)/
│   │   │   │   ├── login/page.tsx
│   │   │   │   └── register/page.tsx
│   │   │   ├── knowledge-bases/
│   │   │   │   ├── page.tsx           # List knowledge bases
│   │   │   │   └── [id]/
│   │   │   │       ├── page.tsx       # KB detail + documents
│   │   │   │       └── documents/
│   │   │   │           └── upload/page.tsx
│   │   │   └── conversations/
│   │   │       ├── page.tsx
│   │   │       └── [id]/page.tsx      # Conversation with streaming chat
│   │   ├── components/
│   │   │   ├── chat/
│   │   │   │   ├── ChatWindow.tsx     # SSE streaming chat UI
│   │   │   │   ├── MessageBubble.tsx
│   │   │   │   └── CitationCard.tsx
│   │   │   └── shared/
│   │   │       ├── Navbar.tsx
│   │   │       └── Sidebar.tsx
│   │   ├── lib/
│   │   │   ├── api-client.ts          # API calls
│   │   │   └── sse-client.ts          # SSE connection management
│   │   └── types/
│   │       └── api.types.ts
│   └── public/
│
└── infra/                             # 🏗️ Infrastructure
    ├── docker/
    │   ├── Dockerfile.api
    │   ├── Dockerfile.stream
    │   ├── docker-compose.yml          # Full stack (apps + infra)
    │   ├── docker-compose.infra.yml    # Infrastructure only
    │   ├── prometheus.yml
    │   ├── otel-collector.yml
    │   └── mongo-init.js              # MongoDB initialization script
    ├── kubernetes/
    │   ├── namespace.yaml
    │   ├── apps/
    │   │   ├── api-deployment.yaml
    │   │   ├── api-service.yaml
    │   │   ├── api-hpa.yaml
    │   │   ├── stream-deployment.yaml
    │   │   ├── stream-service.yaml
    │   │   ├── stream-hpa.yaml
    │   │   └── ingress.yaml
    │   ├── config/
    │   │   ├── configmap.yaml
    │   │   └── secrets.yaml           # Template only — no real secrets
    │   └── monitoring/
    │       ├── prometheus-deployment.yaml
    │       ├── grafana-deployment.yaml
    │       └── network-policy.yaml
    └── github-actions/
        ├── ci.yml                     # Build + Test
        ├── cd-staging.yml             # Deploy to Staging
        ├── cd-production.yml          # Deploy to Production
        └── security-scan.yml          # Trivy + SAST
```

---

## Module Dependency Rules

```
┌─────────────────────────────────────────────────────┐
│                    NexusAI.API                       │
│  (Composition Root — references all modules via     │
│   IModule interfaces, no direct domain references)  │
└─────────────────────────────────────────────────────┘
              │ depends on (contracts only)
              ▼
┌─────────────────────────────────────────────────────┐
│              Module.Contracts                        │
│  (Public interfaces + DTOs only — no domain types)  │
│  ← Referenced by other modules needing integration  │
└─────────────────────────────────────────────────────┘
              │ implements
              ▼
┌──────────────────────┐    ┌──────────────────────────┐
│   Module.Domain      │    │  Module.Application       │
│  (Pure C# — no deps  │◄───│  (CQRS handlers, use      │
│   on Infrastructure) │    │   cases, domain services) │
└──────────────────────┘    └──────────────────────────┘
                                         │
                                         ▼
                            ┌──────────────────────────┐
                            │  Module.Infrastructure    │
                            │  (MongoDB, Redis, HTTP,   │
                            │   storage, LLM providers) │
                            └──────────────────────────┘
```

**Enforced Rules (NetArchTest):**
- `Domain` → has NO dependency on `Application` or `Infrastructure`
- `Application` → has NO dependency on `Infrastructure`
- `ModuleA.Domain` → has NO dependency on `ModuleB.Domain`
- `API` → depends ONLY on module `Contracts`, never on module `Domain` directly
