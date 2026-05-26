# Domain Design — NexusAI Platform

## Table of Contents

1. [Ubiquitous Language](#1-ubiquitous-language)
2. [Bounded Contexts](#2-bounded-contexts)
3. [Context Map](#3-context-map)
4. [Aggregates, Entities, and Value Objects](#4-aggregates-entities-and-value-objects)
5. [Domain Events](#5-domain-events)
6. [Domain Services](#6-domain-services)
7. [Repository Contracts](#7-repository-contracts)
8. [Invariants and Business Rules](#8-invariants-and-business-rules)

---

## 1. Ubiquitous Language

The following terms form the shared vocabulary across all modules and communications within the NexusAI Platform domain. All code, documentation, and conversations MUST use these terms consistently.

| Term | Definition |
|------|-----------|
| **Workspace** | A logical isolation boundary for an organization or team. All resources (knowledge bases, conversations, models) belong to a workspace. |
| **Knowledge Base** | A curated collection of documents indexed for semantic search, scoped to a workspace. |
| **Document** | A unit of content uploaded to a knowledge base (PDF, DOCX, TXT, etc.). Documents are processed into chunks. |
| **Chunk** | A semantically meaningful segment of a document, produced during the chunking phase. Chunks are the unit of retrieval. |
| **Embedding** | A high-dimensional vector representation of text that captures semantic meaning. |
| **Embedding Model** | The model (e.g., `text-embedding-3-small`) used to generate embeddings. |
| **Conversation** | A stateful session of AI interactions between a user and the platform. |
| **Message** | A single turn within a conversation (user query or assistant response). |
| **Context Window** | The set of recent messages and retrieved chunks assembled into a prompt for the LLM. |
| **Prompt Template** | A versioned, parameterized text template used to construct LLM prompts. |
| **LLM Provider** | An external AI service (OpenAI, Ollama, Azure OpenAI) abstracted by the platform. |
| **Model Configuration** | A named configuration combining an LLM provider, model name, temperature, and other hyperparameters. |
| **Pipeline** | A sequence of AI operations (retrieve → augment → generate) executed for a given request. |
| **Retrieval** | The process of finding semantically relevant chunks for a given query. |
| **Augmentation** | Enriching the LLM prompt with retrieved context. |
| **Generation** | The LLM producing a response given a prompt. |
| **Token** | The unit of LLM processing; every request/response is measured in tokens. |
| **Semantic Cache** | A cache storing responses indexed by embedding similarity rather than exact key match. |
| **Agent** | An autonomous AI entity capable of using tools and making decisions to fulfill a goal. |
| **Tool** | A capability available to an Agent (e.g., search, calculator, API call). |
| **Trace** | A distributed trace capturing the full lifecycle of a request across services. |
| **Span** | A single operation within a trace (e.g., "vector search", "llm call"). |
| **User** | An authenticated human interacting with the platform. |
| **Service Account** | A non-human identity used by applications to call the platform APIs. |
| **Role** | A set of permissions assigned to a User within a Workspace. |
| **Ingestion Job** | An asynchronous job processing a document upload through the full pipeline. |

---

## 2. Bounded Contexts

### 2.1 Identity Context

**Responsibility**: Manages authentication, authorization, users, workspaces, and service accounts.

**Core Concepts**: User, Workspace, Role, Permission, ServiceAccount, RefreshToken, ApiKey

**Owns**:
- User identity and credentials
- Workspace membership
- RBAC policy enforcement
- API key lifecycle

**Does NOT own**: Business logic of other modules; delegates authorization decisions to consuming contexts via domain events and policy checks.

---

### 2.2 Knowledge Base Context

**Responsibility**: Manages the lifecycle of knowledge bases and documents from upload through indexing.

**Core Concepts**: KnowledgeBase, Document, DocumentVersion, IngestionJob, ChunkingConfiguration

**Owns**:
- Knowledge base configuration
- Document storage metadata
- Ingestion job orchestration
- Chunking strategy configuration

**Does NOT own**: The actual embedding generation (delegates to Embeddings Context) or the vector storage details.

---

### 2.3 Embeddings Context

**Responsibility**: Manages the generation, storage, and lifecycle of embeddings for all text content.

**Core Concepts**: Chunk, Embedding, EmbeddingJob, EmbeddingModel, VectorIndex

**Owns**:
- Chunk creation and management
- Embedding generation via LLM providers
- Vector index management
- Embedding version management

**Does NOT own**: The source documents (owned by Knowledge Base Context); does not perform retrieval-level ranking.

---

### 2.4 Conversation Context

**Responsibility**: Manages stateful AI conversations, message history, and conversation memory.

**Core Concepts**: Conversation, Message, ConversationMemory, ConversationContext, Turn

**Owns**:
- Conversation state machine
- Message history
- Memory window management
- Session management

**Does NOT own**: RAG retrieval logic (delegates to AI Orchestration); does not own prompt templates.

---

### 2.5 AI Orchestration Context

**Responsibility**: Orchestrates the full RAG pipeline, manages LLM provider routing, and executes AI workflows.

**Core Concepts**: Pipeline, PipelineStep, LLMProvider, ModelConfiguration, RetrievalResult, ProviderRouter, AiWorkflow

**Owns**:
- Pipeline execution engine
- LLM provider abstraction and routing
- Retrieval orchestration
- Context assembly (augmentation)
- Fallback and retry strategies

**Does NOT own**: Vector storage (owned by Embeddings); does not own conversation state.

---

### 2.6 Prompt Management Context

**Responsibility**: Manages prompt templates, versioning, variable injection, and prompt library.

**Core Concepts**: PromptTemplate, PromptVersion, Variable, RenderedPrompt, PromptCategory

**Owns**:
- Prompt template CRUD and versioning
- Variable schema definition
- Template rendering engine
- Prompt library and categorization

**Does NOT own**: How prompts are used by the LLM; does not own model configuration.

---

### 2.7 Observability Context

**Responsibility**: Collects, stores, and exposes AI-specific operational metrics and traces.

**Core Concepts**: AiTrace, TokenUsageRecord, CostRecord, PerformanceSample, Alert

**Owns**:
- AI token tracking
- Cost accounting per workspace/user
- Custom AI span enrichment
- Budget alerting

**Does NOT own**: Infrastructure-level metrics (delegated to Prometheus/Grafana); does not own business logic.

---

## 3. Context Map

```
┌─────────────────────────────────────────────────────────────────────┐
│                        Context Map                                  │
│                                                                     │
│  ┌──────────────┐        ┌──────────────────────┐                  │
│  │   Identity   │──U/D──▶│   All Contexts       │                  │
│  │   Context    │        │ (upstream auth source)│                  │
│  └──────────────┘        └──────────────────────┘                  │
│                                                                     │
│  ┌──────────────┐  ACL   ┌──────────────┐  ACL   ┌─────────────┐  │
│  │  Knowledge   │──────▶│  Embeddings  │──────▶│    AI Orch. │  │
│  │  Base Ctx    │        │  Context     │        │   Context   │  │
│  └──────────────┘        └──────────────┘        └─────────────┘  │
│         │                                               │           │
│         │ Domain Event                         Domain Event │       │
│         │ (DocumentIngested)                  (PipelineCompleted)   │
│         ▼                                               ▼           │
│  ┌──────────────┐  ACL   ┌──────────────┐              │           │
│  │ Conversation │◀──────│   Prompt     │              │           │
│  │  Context     │        │  Mgmt Ctx    │              │           │
│  └──────────────┘        └──────────────┘              │           │
│         │                                               │           │
│         └────────────────────────────────▶─────────────┘           │
│                                    Domain Events                    │
│                                                                     │
│  ┌──────────────────────────────────────────────────────────────┐  │
│  │                  Observability Context                       │  │
│  │          (subscribes to ALL domain events for tracing)       │  │
│  └──────────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────────┘

Legend:
  U/D = Upstream/Downstream
  ACL = Anti-Corruption Layer
```

**Relationships:**
- Identity → All: **Upstream/Downstream** — Identity is the upstream authority for authentication
- Knowledge Base → Embeddings: **Customer/Supplier** with ACL — Embeddings context adapts to Knowledge Base's document model
- Embeddings → AI Orchestration: **Customer/Supplier** with ACL — Orchestration uses embeddings for retrieval
- Conversation → AI Orchestration: **Partnership** — Tightly coordinated for request processing
- Prompt Management → AI Orchestration: **Conformist** — Orchestration conforms to Prompt Management's template model

---

## 4. Aggregates, Entities, and Value Objects

### 4.1 Identity Context

#### Aggregate: `User`
```
User (Aggregate Root)
├── UserId          [Value Object]  — GUID, immutable
├── Email           [Value Object]  — Validated email address
├── PasswordHash    [Value Object]  — Bcrypt hash, never exposed
├── DisplayName     [Value Object]  — 1–100 characters
├── Status          [Value Object]  — Enum: Active | Suspended | PendingVerification
├── WorkspaceMemberships [Entity]*  — List<WorkspaceMembership>
├── RefreshTokens   [Entity]*       — List<RefreshToken> (max 5 active)
└── CreatedAt, UpdatedAt            — Audit timestamps

Invariants:
  - Email must be unique across all users
  - A user must have at least one workspace membership after activation
  - Cannot have more than 5 active refresh tokens
```

#### Aggregate: `Workspace`
```
Workspace (Aggregate Root)
├── WorkspaceId     [Value Object]  — GUID, immutable
├── Slug            [Value Object]  — URL-safe, unique identifier (e.g., "acme-corp")
├── Name            [Value Object]  — Display name
├── Plan            [Value Object]  — Enum: Free | Starter | Enterprise
├── Quotas          [Value Object]  — TokenBudget, StorageLimit, DocumentLimit
├── Members         [Entity]*       — List<WorkspaceMember>
├── ApiKeys         [Entity]*       — List<ApiKey>
└── Status          [Value Object]  — Active | Suspended | Archived

Invariants:
  - Slug must be globally unique and immutable after creation
  - Workspace must have exactly one Owner role member
  - Cannot be deleted if it has active conversations
```

#### Value Object: `Permission`
```
Permission
├── Resource    — e.g., "knowledge-base", "conversation", "prompt"
├── Action      — e.g., "read", "write", "delete", "admin"
└── Scope       — e.g., "workspace", "own"
```

---

### 4.2 Knowledge Base Context

#### Aggregate: `KnowledgeBase`
```
KnowledgeBase (Aggregate Root)
├── KnowledgeBaseId     [Value Object]  — GUID, immutable
├── WorkspaceId         [Value Object]  — Reference to Workspace (cross-context)
├── Name                [Value Object]  — 1–100 characters
├── Description         [Value Object]  — Optional, max 500 chars
├── ChunkingConfig      [Value Object]  — ChunkSize, Overlap, Strategy
├── EmbeddingModelId    [Value Object]  — Reference to embedding model config
├── IndexStatus         [Value Object]  — Enum: Empty | Indexing | Ready | Error
├── DocumentCount       [Value Object]  — Derived from Documents
├── Statistics          [Value Object]  — TotalChunks, TotalTokens, LastUpdated
└── Status              [Value Object]  — Active | Archived

Invariants:
  - ChunkSize must be between 128 and 8192 tokens
  - Chunk overlap must be < 50% of chunk size
  - Cannot be archived while IngestionJobs are running
```

#### Aggregate: `Document`
```
Document (Aggregate Root)
├── DocumentId          [Value Object]  — GUID, immutable
├── KnowledgeBaseId     [Value Object]  — Parent knowledge base
├── FileName            [Value Object]  — Original filename with extension
├── FileHash            [Value Object]  — SHA-256 hash for deduplication
├── MimeType            [Value Object]  — Validated MIME type
├── FileSizeBytes       [Value Object]  — Must be > 0 and < configured max
├── StoragePath         [Value Object]  — Object storage location (opaque)
├── ProcessingStatus    [Value Object]  — Enum: Pending | Processing | Indexed | Failed
├── Versions            [Entity]*       — List<DocumentVersion>
├── ActiveVersion       [Entity]        — Pointer to current version
├── Metadata            [Value Object]  — Dictionary<string, string> of custom metadata
└── IngestionJobId      [Value Object]  — Reference to current/last job

Invariants:
  - FileHash must be unique within a knowledge base (deduplication)
  - Cannot re-index a document that is currently being processed
  - MimeType must be in the configured allowed list
```

#### Entity: `IngestionJob`
```
IngestionJob (Entity, within Document aggregate)
├── JobId               — GUID
├── DocumentId          — Parent document
├── Status              — Pending | Running | Completed | Failed
├── Steps               — List<IngestionStep> (parse, chunk, embed, index)
├── StartedAt           — Timestamp
├── CompletedAt         — Nullable timestamp
├── ErrorDetails        — Nullable error message and stack
└── RetryCount          — Number of retry attempts
```

---

### 4.3 Embeddings Context

#### Aggregate: `ChunkCollection`
```
ChunkCollection (Aggregate Root)
├── CollectionId        [Value Object]  — GUID
├── DocumentId          [Value Object]  — Source document reference
├── KnowledgeBaseId     [Value Object]  — Parent knowledge base
├── EmbeddingModel      [Value Object]  — Model name + version
├── VectorDimensions    [Value Object]  — e.g., 1536 for OpenAI
├── Chunks              [Entity]*       — List<Chunk>
└── CreatedAt           — Timestamp

Invariants:
  - All chunks in a collection must use the same embedding model
  - Cannot add chunks after collection is marked as complete
```

#### Entity: `Chunk`
```
Chunk (Entity)
├── ChunkId             — GUID
├── CollectionId        — Parent collection
├── SequenceIndex       — Position in original document (0-based)
├── Content             [Value Object]  — The text content of the chunk
├── ContentHash         [Value Object]  — SHA-256 of content for change detection
├── TokenCount          [Value Object]  — Number of tokens in content
├── Embedding           [Value Object]  — Float[] vector (nullable until generated)
├── EmbeddingStatus     — NotGenerated | Generated | Failed
├── PageNumbers         [Value Object]  — Optional list of source page numbers
└── Metadata            [Value Object]  — Inherited from document + chunk-specific
```

#### Value Object: `Embedding`
```
Embedding
├── Vector          — float[] (immutable once set)
├── ModelName       — Name of the model that produced this embedding
├── ModelVersion    — Version of the model
├── GeneratedAt     — Timestamp of generation
└── TokensUsed      — Tokens consumed to generate this embedding
```

---

### 4.4 Conversation Context

#### Aggregate: `Conversation`
```
Conversation (Aggregate Root)
├── ConversationId      [Value Object]  — GUID, immutable
├── WorkspaceId         [Value Object]  — Owning workspace
├── UserId              [Value Object]  — Owning user
├── Title               [Value Object]  — Auto-generated or user-defined
├── KnowledgeBaseId     [Value Object]  — Optional; null for LLM-only conversations
├── ModelConfigId       [Value Object]  — Active model configuration
├── Messages            [Entity]*       — List<Message> (ordered)
├── MemoryConfig        [Value Object]  — WindowSize, SummaryEnabled, MaxTokens
├── Status              [Value Object]  — Active | Archived | Deleted
└── Metadata            [Value Object]  — Arbitrary metadata

Invariants:
  - Cannot add messages to an archived or deleted conversation
  - Message count cannot exceed workspace quota
  - First message must always be from role "user"
```

#### Entity: `Message`
```
Message (Entity)
├── MessageId           — GUID, immutable
├── ConversationId      — Parent conversation
├── Role                — Enum: User | Assistant | System | Tool
├── Content             [Value Object]  — MessageContent (text or multipart)
├── Citations           [Value Object]* — List<Citation> (chunk references)
├── TokenUsage          [Value Object]  — PromptTokens, CompletionTokens, TotalTokens
├── ModelUsed           [Value Object]  — Which model generated this message
├── Latency             [Value Object]  — Time to first token, total time
├── IsStreamed          — Boolean
└── CreatedAt           — Timestamp
```

#### Value Object: `Citation`
```
Citation
├── ChunkId         — Reference to source chunk
├── DocumentId      — Reference to source document
├── DocumentName    — Display name
├── RelevanceScore  — Cosine similarity score (0.0–1.0)
└── Excerpt         — Short text excerpt from the chunk
```

---

### 4.5 AI Orchestration Context

#### Aggregate: `Pipeline`
```
Pipeline (Aggregate Root)
├── PipelineId          [Value Object]  — GUID
├── WorkspaceId         [Value Object]
├── Name                [Value Object]  — Unique within workspace
├── Steps               [Entity]*       — Ordered list of PipelineStep
├── RouterConfig        [Value Object]  — Model selection strategy
├── RetryPolicy         [Value Object]  — MaxRetries, BackoffStrategy
├── Status              — Draft | Active | Deprecated
└── Version             [Value Object]  — Semantic version

Invariants:
  - Pipeline must have at least one GenerationStep
  - Cannot activate a pipeline with validation errors
  - Deprecated pipelines cannot be activated
```

#### Value Object: `ModelConfiguration`
```
ModelConfiguration
├── ConfigId        — Unique identifier
├── ProviderName    — "openai" | "ollama" | "azure-openai"
├── ModelName       — e.g., "gpt-4o", "llama3.2"
├── Temperature     — 0.0–2.0
├── MaxTokens       — 1–128000
├── TopP            — 0.0–1.0
├── SystemPrompt    — Optional system prompt override
└── Timeout         — Request timeout in seconds
```

---

### 4.6 Prompt Management Context

#### Aggregate: `PromptTemplate`
```
PromptTemplate (Aggregate Root)
├── TemplateId          [Value Object]  — GUID
├── WorkspaceId         [Value Object]
├── Name                [Value Object]  — Unique within workspace
├── Category            [Value Object]  — Enum: RAG | Chat | Summarization | Custom
├── Versions            [Entity]*       — List<PromptVersion>
├── ActiveVersionId     [Value Object]  — Pointer to current version
├── Variables           [Value Object]* — List<TemplateVariable> schema
└── Status              — Draft | Published | Deprecated

Invariants:
  - Cannot publish a template with undefined variable references
  - Active version cannot be deleted
  - Variable names must be unique within a template
```

#### Entity: `PromptVersion`
```
PromptVersion (Entity)
├── VersionId           — GUID
├── TemplateId          — Parent template
├── VersionNumber       — Semantic version (e.g., "1.2.0")
├── SystemContent       — System prompt content (nullable)
├── UserContent         — User message template content
├── AssistantPrefix     — Optional assistant response prefix
├── CreatedBy           — User reference
├── Notes               — Change notes
└── CreatedAt           — Timestamp
```

---

## 5. Domain Events

Domain events are the primary mechanism for **decoupled cross-context communication** within the Modular Monolith. They are published in-process via the internal event bus (MediatR) and can be persisted to Redis Streams for async processing.

### 5.1 Identity Context Events

| Event | Payload | Consumers |
|-------|---------|-----------|
| `UserRegistered` | UserId, Email, WorkspaceId | Conversation, Observability |
| `UserActivated` | UserId | Identity (self) |
| `WorkspaceCreated` | WorkspaceId, OwnerId, Plan | KnowledgeBase, Observability |
| `ApiKeyCreated` | ApiKeyId, WorkspaceId | Observability |
| `ApiKeyRevoked` | ApiKeyId, WorkspaceId | AI Orchestration (invalidate cache) |

### 5.2 Knowledge Base Context Events

| Event | Payload | Consumers |
|-------|---------|-----------|
| `KnowledgeBaseCreated` | KnowledgeBaseId, WorkspaceId, Config | Observability |
| `DocumentUploaded` | DocumentId, KnowledgeBaseId, FileHash | Embeddings (trigger embedding) |
| `DocumentProcessingStarted` | DocumentId, JobId | Observability |
| `DocumentIndexed` | DocumentId, ChunkCount, TokensUsed | KnowledgeBase (update stats), Observability |
| `DocumentIndexingFailed` | DocumentId, JobId, Error | Observability, Identity (notify owner) |
| `DocumentDeleted` | DocumentId, KnowledgeBaseId | Embeddings (delete chunks) |

### 5.3 Embeddings Context Events

| Event | Payload | Consumers |
|-------|---------|-----------|
| `ChunksCreated` | CollectionId, DocumentId, ChunkCount | Embeddings (trigger embedding jobs) |
| `EmbeddingsGenerated` | CollectionId, ChunkCount, ModelName, TokensUsed | KnowledgeBase (mark indexed), Observability |
| `EmbeddingFailed` | CollectionId, ChunkId, Error | KnowledgeBase (mark failed) |
| `ChunksDeleted` | CollectionId, DocumentId | Observability |

### 5.4 Conversation Context Events

| Event | Payload | Consumers |
|-------|---------|-----------|
| `ConversationStarted` | ConversationId, UserId, WorkspaceId | Observability |
| `MessageReceived` | MessageId, ConversationId, Role | AI Orchestration (trigger pipeline) |
| `MessageGenerated` | MessageId, ConversationId, TokenUsage | Observability (token tracking) |
| `ConversationArchived` | ConversationId | Observability |

### 5.5 AI Orchestration Context Events

| Event | Payload | Consumers |
|-------|---------|-----------|
| `PipelineExecutionStarted` | ExecutionId, PipelineId, ConversationId | Observability |
| `RetrievalCompleted` | ExecutionId, ChunkCount, SearchLatency | Observability |
| `LlmCallStarted` | ExecutionId, Provider, Model | Observability |
| `LlmCallCompleted` | ExecutionId, TokenUsage, Latency | Observability, Conversation |
| `LlmCallFailed` | ExecutionId, Provider, Error, RetryCount | Observability, AI Orchestration (retry) |
| `SemanticCacheHit` | QueryHash, CachedAt, SimilarityScore | Observability |
| `PipelineExecutionCompleted` | ExecutionId, TotalLatency, TotalTokens | Observability |

---

## 6. Domain Services

Domain services encapsulate business logic that doesn't naturally belong to a single aggregate.

### `EmbeddingGenerationService` (Embeddings Context)
Coordinates the embedding pipeline for a chunk collection: validates model availability, batches chunks for efficient API calls, handles rate limiting, and persists results.

### `RetrievalService` (AI Orchestration Context)
Executes vector similarity search across a knowledge base: generates query embedding, queries vector index, re-ranks results, and assembles the retrieval result set with relevance scores.

### `ContextAssemblyService` (AI Orchestration Context)
Assembles the LLM context window from: retrieved chunks, conversation history (within memory window), system prompt, and user query. Manages token budget allocation across context components.

### `ChunkingService` (Embeddings Context)
Applies configurable chunking strategies (fixed-size, recursive, semantic) to raw document text, producing a normalized `ChunkCollection`.

### `ProviderRoutingService` (AI Orchestration Context)
Selects the appropriate LLM provider and model based on: routing rules, current provider health status, cost optimization settings, and model capability requirements.

---

## 7. Repository Contracts

All repositories are defined as interfaces in the domain layer, with infrastructure implementations in the data access layer.

```csharp
// Identity Context
public interface IUserRepository
{
    Task<User?> FindByIdAsync(UserId id, CancellationToken ct);
    Task<User?> FindByEmailAsync(Email email, CancellationToken ct);
    Task<bool> ExistsAsync(Email email, CancellationToken ct);
    Task SaveAsync(User user, CancellationToken ct);
}

// Knowledge Base Context
public interface IKnowledgeBaseRepository
{
    Task<KnowledgeBase?> FindByIdAsync(KnowledgeBaseId id, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeBase>> FindByWorkspaceAsync(WorkspaceId workspaceId, CancellationToken ct);
    Task SaveAsync(KnowledgeBase kb, CancellationToken ct);
    Task DeleteAsync(KnowledgeBaseId id, CancellationToken ct);
}

// Embeddings Context
public interface IChunkRepository
{
    Task<IReadOnlyList<Chunk>> FindByDocumentAsync(DocumentId documentId, CancellationToken ct);
    Task<IReadOnlyList<Chunk>> VectorSearchAsync(float[] queryVector, KnowledgeBaseId kbId, int topK, float minScore, CancellationToken ct);
    Task SaveCollectionAsync(ChunkCollection collection, CancellationToken ct);
    Task DeleteByDocumentAsync(DocumentId documentId, CancellationToken ct);
}

// Conversation Context
public interface IConversationRepository
{
    Task<Conversation?> FindByIdAsync(ConversationId id, CancellationToken ct);
    Task<IReadOnlyList<Conversation>> FindByUserAsync(UserId userId, WorkspaceId workspaceId, CancellationToken ct);
    Task SaveAsync(Conversation conversation, CancellationToken ct);
}
```

---

## 8. Invariants and Business Rules

### Cross-Context Invariants

1. **Workspace Isolation**: No data from one workspace can be accessed by users of another workspace. Enforced at the repository and API gateway layers.

2. **Token Budget**: Each workspace has a monthly token budget. Pipeline execution is blocked when the budget is exhausted. Enforced in AI Orchestration via a domain service that reads from the Observability context.

3. **Embedding Model Consistency**: All chunks in a knowledge base must use the same embedding model version. Changing the embedding model requires re-indexing all documents.

4. **Conversation Ownership**: Only the creator of a conversation (or workspace admins) can access its messages. Enforced at both API and repository layers.

### Business Rules

| Rule | Context | Enforcement |
|------|---------|-------------|
| Maximum 1,000 documents per knowledge base (Free plan) | Knowledge Base | Domain aggregate invariant |
| Maximum chunk size of 8,192 tokens | Embeddings | Value object validation |
| Maximum 100 active conversations per user | Conversation | Domain aggregate invariant |
| Semantic cache TTL: 24 hours (configurable) | AI Orchestration | Infrastructure cache policy |
| Prompt template variables must match at render time | Prompt Management | Domain service validation |
| API keys expire after 90 days (configurable per workspace) | Identity | Domain aggregate invariant |
