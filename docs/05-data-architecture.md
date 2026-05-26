# Data Architecture — NexusAI Platform

## Table of Contents

1. [Data Storage Strategy](#1-data-storage-strategy)
2. [MongoDB Collections Design](#2-mongodb-collections-design)
3. [Vector Search Structure](#3-vector-search-structure)
4. [Redis Strategy](#4-redis-strategy)
5. [Caching Strategy](#5-caching-strategy)
6. [Embedding Lifecycle](#6-embedding-lifecycle)
7. [Data Partitioning and Isolation](#7-data-partitioning-and-isolation)
8. [Data Retention and Archival](#8-data-retention-and-archival)

---

## 1. Data Storage Strategy

| Store | Purpose | Data Types |
|-------|---------|-----------|
| **MongoDB Atlas** | Primary data store + Vector Search | Domain data, documents, chunks, vectors |
| **Redis** | Cache + Pub/Sub + Streams | Sessions, semantic cache, job queues, events |
| **Object Storage** | Binary file storage | PDF, DOCX, image files (raw documents) |

### Why MongoDB for Vector Search?

MongoDB Atlas Vector Search eliminates the need for a separate vector database (Pinecone, Weaviate, Qdrant) by:
- Storing documents and their embeddings in the same collection
- Enabling hybrid queries (metadata filter + vector similarity in one query)
- Reducing infrastructure complexity and operational overhead
- Supporting production-grade ANN (Approximate Nearest Neighbor) with HNSW indexing

---

## 2. MongoDB Collections Design

All collections are prefixed with their module name for clear ownership:

### Database: `nexusai`

#### `identity.users`
```json
{
  "_id": "ObjectId",
  "userId": "uuid-v4",
  "email": "user@example.com",
  "passwordHash": "$2b$12$...",
  "displayName": "Alex Johnson",
  "status": "Active",
  "workspaceMemberships": [
    {
      "workspaceId": "uuid-v4",
      "role": "Owner",
      "joinedAt": "ISODate"
    }
  ],
  "createdAt": "ISODate",
  "updatedAt": "ISODate",
  "_version": 1
}
```

**Indexes**:
```javascript
db.identity.users.createIndex({ "email": 1 }, { unique: true })
db.identity.users.createIndex({ "userId": 1 }, { unique: true })
db.identity.users.createIndex({ "workspaceMemberships.workspaceId": 1 })
```

---

#### `identity.workspaces`
```json
{
  "_id": "ObjectId",
  "workspaceId": "uuid-v4",
  "slug": "acme-corp",
  "name": "ACME Corporation",
  "plan": "Enterprise",
  "quotas": {
    "monthlyTokenBudget": 10000000,
    "storageLimitBytes": 10737418240,
    "documentLimit": 10000,
    "maxKnowledgeBases": 50,
    "maxConcurrentJobs": 10
  },
  "members": [
    {
      "userId": "uuid-v4",
      "role": "Owner",
      "addedAt": "ISODate"
    }
  ],
  "settings": {
    "defaultEmbeddingModel": "text-embedding-3-small",
    "defaultLlmModel": "gpt-4o-mini",
    "allowedProviders": ["openai", "ollama"],
    "semanticCacheEnabled": true,
    "semanticCacheTtlSeconds": 86400
  },
  "status": "Active",
  "createdAt": "ISODate",
  "updatedAt": "ISODate",
  "_version": 1
}
```

**Indexes**:
```javascript
db.identity.workspaces.createIndex({ "workspaceId": 1 }, { unique: true })
db.identity.workspaces.createIndex({ "slug": 1 }, { unique: true })
db.identity.workspaces.createIndex({ "status": 1 })
```

---

#### `identity.api_keys`
```json
{
  "_id": "ObjectId",
  "apiKeyId": "uuid-v4",
  "workspaceId": "uuid-v4",
  "keyHash": "sha256-hash-of-actual-key",
  "keyPrefix": "nxai_",
  "name": "Production API Key",
  "lastFourChars": "a3f9",
  "permissions": ["knowledge-base:read", "conversation:write"],
  "expiresAt": "ISODate",
  "lastUsedAt": "ISODate",
  "status": "Active",
  "createdBy": "uuid-v4",
  "createdAt": "ISODate"
}
```

**Indexes**:
```javascript
db.identity.api_keys.createIndex({ "keyHash": 1 }, { unique: true })
db.identity.api_keys.createIndex({ "workspaceId": 1, "status": 1 })
db.identity.api_keys.createIndex({ "expiresAt": 1 }, { expireAfterSeconds: 0 })
```

---

#### `kb.knowledge_bases`
```json
{
  "_id": "ObjectId",
  "knowledgeBaseId": "uuid-v4",
  "workspaceId": "uuid-v4",
  "name": "HR Policy Documents",
  "description": "All HR policies and procedures",
  "chunkingConfig": {
    "strategy": "Recursive",
    "chunkSize": 512,
    "chunkOverlap": 64,
    "separators": ["\n\n", "\n", ". ", " "]
  },
  "embeddingConfig": {
    "provider": "openai",
    "modelName": "text-embedding-3-small",
    "dimensions": 1536
  },
  "statistics": {
    "documentCount": 142,
    "totalChunks": 8934,
    "totalTokensIndexed": 4521000,
    "lastUpdatedAt": "ISODate"
  },
  "indexStatus": "Ready",
  "status": "Active",
  "createdBy": "uuid-v4",
  "createdAt": "ISODate",
  "updatedAt": "ISODate",
  "_version": 3
}
```

---

#### `kb.documents`
```json
{
  "_id": "ObjectId",
  "documentId": "uuid-v4",
  "knowledgeBaseId": "uuid-v4",
  "workspaceId": "uuid-v4",
  "fileName": "hr-policy-2024.pdf",
  "fileHash": "sha256:abc123...",
  "mimeType": "application/pdf",
  "fileSizeBytes": 2457600,
  "storagePath": "workspaces/ws-id/documents/doc-id/hr-policy-2024.pdf",
  "processingStatus": "Indexed",
  "activeVersionId": "uuid-v4",
  "versions": [
    {
      "versionId": "uuid-v4",
      "versionNumber": 1,
      "fileHash": "sha256:abc123...",
      "uploadedAt": "ISODate",
      "uploadedBy": "uuid-v4"
    }
  ],
  "metadata": {
    "department": "HR",
    "documentType": "Policy",
    "effectiveDate": "2024-01-01",
    "author": "Legal Team"
  },
  "ingestionJob": {
    "jobId": "uuid-v4",
    "startedAt": "ISODate",
    "completedAt": "ISODate",
    "totalChunks": 63,
    "tokensUsed": 31800
  },
  "createdAt": "ISODate",
  "updatedAt": "ISODate",
  "_version": 1
}
```

**Indexes**:
```javascript
db.kb.documents.createIndex({ "documentId": 1 }, { unique: true })
db.kb.documents.createIndex({ "knowledgeBaseId": 1, "processingStatus": 1 })
db.kb.documents.createIndex({ "fileHash": 1, "knowledgeBaseId": 1 }, { unique: true })
db.kb.documents.createIndex({ "workspaceId": 1 })
```

---

#### `embeddings.chunks` ← Vector Search Collection

This is the most performance-critical collection. It stores both the text content and embeddings.

```json
{
  "_id": "ObjectId",
  "chunkId": "uuid-v4",
  "documentId": "uuid-v4",
  "knowledgeBaseId": "uuid-v4",
  "workspaceId": "uuid-v4",
  "sequenceIndex": 0,
  "content": "The refund policy allows customers to request a full refund within 30 days of purchase...",
  "contentHash": "sha256:def456...",
  "tokenCount": 87,
  "embedding": [0.0023, -0.0184, 0.0045, "...1536 dimensions total..."],
  "embeddingModel": "text-embedding-3-small",
  "embeddingModelVersion": "3",
  "embeddingStatus": "Generated",
  "pageNumbers": [1, 2],
  "metadata": {
    "documentName": "hr-policy-2024.pdf",
    "section": "Refund Policy",
    "department": "HR",
    "documentType": "Policy"
  },
  "createdAt": "ISODate",
  "updatedAt": "ISODate"
}
```

---

#### `conversations.conversations`
```json
{
  "_id": "ObjectId",
  "conversationId": "uuid-v4",
  "workspaceId": "uuid-v4",
  "userId": "uuid-v4",
  "title": "Refund Policy Questions",
  "knowledgeBaseId": "uuid-v4",
  "modelConfigId": "uuid-v4",
  "memoryConfig": {
    "windowSize": 20,
    "summaryEnabled": false,
    "maxContextTokens": 8000
  },
  "messageCount": 12,
  "lastMessageAt": "ISODate",
  "status": "Active",
  "metadata": {},
  "createdAt": "ISODate",
  "updatedAt": "ISODate",
  "_version": 12
}
```

---

#### `conversations.messages`
```json
{
  "_id": "ObjectId",
  "messageId": "uuid-v4",
  "conversationId": "uuid-v4",
  "workspaceId": "uuid-v4",
  "role": "Assistant",
  "content": "According to the HR policy documentation, customers can request a full refund...",
  "citations": [
    {
      "chunkId": "uuid-v4",
      "documentId": "uuid-v4",
      "documentName": "hr-policy-2024.pdf",
      "relevanceScore": 0.9234,
      "excerpt": "The refund policy allows customers to request..."
    }
  ],
  "tokenUsage": {
    "promptTokens": 2340,
    "completionTokens": 187,
    "totalTokens": 2527
  },
  "modelUsed": {
    "provider": "openai",
    "modelName": "gpt-4o-mini",
    "modelVersion": "2024-07-18"
  },
  "performance": {
    "timeToFirstTokenMs": 423,
    "totalLatencyMs": 2108,
    "isStreamed": true,
    "cacheHit": false
  },
  "createdAt": "ISODate"
}
```

**Indexes**:
```javascript
db.conversations.messages.createIndex({ "conversationId": 1, "createdAt": 1 })
db.conversations.messages.createIndex({ "workspaceId": 1 })
// TTL index for automatic cleanup of old messages (optional, configurable)
db.conversations.messages.createIndex({ "createdAt": 1 }, { expireAfterSeconds: 7776000 }) // 90 days
```

---

#### `prompts.templates`
```json
{
  "_id": "ObjectId",
  "templateId": "uuid-v4",
  "workspaceId": "uuid-v4",
  "name": "RAG Answer Template",
  "category": "RAG",
  "activeVersionId": "uuid-v4",
  "variables": [
    { "name": "context", "type": "string", "required": true, "description": "Retrieved context chunks" },
    { "name": "query", "type": "string", "required": true, "description": "User question" },
    { "name": "chat_history", "type": "string", "required": false, "description": "Conversation history" }
  ],
  "versions": [
    {
      "versionId": "uuid-v4",
      "versionNumber": "1.2.0",
      "systemContent": "You are a helpful AI assistant. Answer questions based ONLY on the provided context. If the answer is not in the context, say you don't know.",
      "userContent": "Context:\n{context}\n\nChat History:\n{chat_history}\n\nQuestion: {query}\n\nAnswer:",
      "notes": "Added chat history support",
      "createdBy": "uuid-v4",
      "createdAt": "ISODate"
    }
  ],
  "status": "Published",
  "createdBy": "uuid-v4",
  "createdAt": "ISODate",
  "updatedAt": "ISODate"
}
```

---

#### `observability.token_usage`
```json
{
  "_id": "ObjectId",
  "recordId": "uuid-v4",
  "workspaceId": "uuid-v4",
  "userId": "uuid-v4",
  "conversationId": "uuid-v4",
  "provider": "openai",
  "modelName": "gpt-4o-mini",
  "operation": "completion",
  "promptTokens": 2340,
  "completionTokens": 187,
  "totalTokens": 2527,
  "estimatedCostUsd": 0.000758,
  "latencyMs": 2108,
  "cacheHit": false,
  "traceId": "otel-trace-id",
  "recordedAt": "ISODate"
}
```

**Indexes**:
```javascript
db.observability.token_usage.createIndex({ "workspaceId": 1, "recordedAt": -1 })
db.observability.token_usage.createIndex({ "recordedAt": 1 }, { expireAfterSeconds: 7776000 }) // 90 days
```

---

## 3. Vector Search Structure

### Atlas Vector Search Index Configuration

```json
{
  "name": "chunks_vector_index",
  "type": "vectorSearch",
  "definition": {
    "fields": [
      {
        "type": "vector",
        "path": "embedding",
        "numDimensions": 1536,
        "similarity": "cosine"
      },
      {
        "type": "filter",
        "path": "knowledgeBaseId"
      },
      {
        "type": "filter",
        "path": "workspaceId"
      },
      {
        "type": "filter",
        "path": "embeddingStatus"
      },
      {
        "type": "filter",
        "path": "metadata.department"
      }
    ]
  }
}
```

### Vector Search Query Pattern

```javascript
// MongoDB Aggregation Pipeline for Vector Search
db.embeddings.chunks.aggregate([
  {
    $vectorSearch: {
      index: "chunks_vector_index",
      path: "embedding",
      queryVector: [/* float[1536] query embedding */],
      numCandidates: 150,  // examine 150 candidates (oversampling for accuracy)
      limit: 10,           // return top 10
      filter: {
        "knowledgeBaseId": "uuid-v4",
        "embeddingStatus": "Generated"
      }
    }
  },
  {
    $addFields: {
      "relevanceScore": { "$meta": "vectorSearchScore" }
    }
  },
  {
    $match: {
      "relevanceScore": { $gte: 0.7 }  // minimum similarity threshold
    }
  },
  {
    $project: {
      "chunkId": 1,
      "documentId": 1,
      "content": 1,
      "metadata": 1,
      "sequenceIndex": 1,
      "relevanceScore": 1
    }
  }
])
```

### Hybrid Search (Vector + Keyword)

```javascript
// Hybrid search combining vector similarity with full-text search
db.embeddings.chunks.aggregate([
  {
    $search: {
      "index": "chunks_text_index",
      "text": {
        "query": "refund policy 30 days",
        "path": "content"
      }
    }
  },
  // Combine with vector search results using Reciprocal Rank Fusion
  // ...
])
```

---

## 4. Redis Strategy

### Key Namespacing

```
nexusai:{module}:{concern}:{identifier}

Examples:
  nexusai:identity:session:{userId}           → User session data (15min TTL)
  nexusai:identity:ratelimit:{userId}:{route} → Rate limit counter (1min TTL)
  nexusai:embeddings:semantic-cache:{hash}    → Semantic cache entry (24h TTL)
  nexusai:ai:model-health:{provider}          → Provider health status (30s TTL)
  nexusai:kb:doc-status:{documentId}          → Document processing status (1h TTL)
```

### Redis Streams (Job Queues)

```
nexusai:jobs:ingestion      → Document ingestion jobs
nexusai:jobs:embedding      → Embedding generation jobs  
nexusai:jobs:ai-pipeline    → Async AI pipeline execution
nexusai:events:domain       → Durable domain events (outbox)

Consumer Groups:
  nexusai:jobs:ingestion     → CG: ingestion-workers
  nexusai:jobs:embedding     → CG: embedding-workers
  nexusai:jobs:ai-pipeline   → CG: ai-pipeline-workers
```

### Redis Data Structures Used

| Use Case | Data Structure | Key Pattern | TTL |
|----------|---------------|-------------|-----|
| User sessions | Hash | `identity:session:{userId}` | 15 min |
| JWT blacklist | Set | `identity:jwt-blacklist` | Token expiry |
| Rate limiting | String (INCR) | `identity:ratelimit:{userId}:{window}` | 1 min |
| Semantic cache entries | Hash | `embeddings:semantic-cache:{queryHash}` | 24 h |
| Semantic cache index | Sorted Set | `embeddings:semantic-cache:index:{kbId}` | 24 h |
| Provider health | String | `ai:provider-health:{provider}` | 30 s |
| Document status | Hash | `kb:doc-status:{docId}` | 1 h |
| Workspace quotas | Hash | `identity:quotas:{workspaceId}` | 5 min |
| Job queue | Stream | `jobs:*` | Persistent |
| Domain events | Stream | `events:domain` | 7 days |

---

## 5. Caching Strategy

### Cache Layers

```
Request
  │
  ├─▶ [L1] In-Memory Cache (IMemoryCache)
  │         Hit: < 1ms
  │         Use: Hot configuration data, permission maps
  │         TTL: 60–300 seconds
  │
  ├─▶ [L2] Redis Distributed Cache
  │         Hit: 1–5ms
  │         Use: Session data, workspace config, computed values
  │         TTL: 5–60 minutes
  │
  └─▶ [L3] Semantic Cache (Redis + Vector Similarity)
            Hit: 5–20ms (embedding lookup + similarity check)
            Use: LLM responses for semantically similar queries
            TTL: 24 hours
```

### Semantic Cache Implementation

The semantic cache stores LLM responses indexed by the embedding of the original query. On a new query:

1. Generate embedding for the new query
2. Compare against cached query embeddings (cosine similarity)
3. If similarity > threshold (0.92): return cached response
4. Otherwise: execute full pipeline and cache result

```csharp
public class SemanticCacheService : ISemanticCache
{
    private const float SimilarityThreshold = 0.92f;

    public async Task<CachedResponse?> TryGetAsync(
        string query, 
        Guid knowledgeBaseId, 
        CancellationToken ct)
    {
        var queryEmbedding = await _embeddingProvider.GenerateAsync(query, ct);
        
        // Get all cached query embeddings for this KB
        var cachedEntries = await _redis.GetCacheIndexAsync(knowledgeBaseId, ct);
        
        var bestMatch = cachedEntries
            .Select(e => (Entry: e, Score: CosineSimilarity(queryEmbedding, e.QueryEmbedding)))
            .Where(x => x.Score >= SimilarityThreshold)
            .OrderByDescending(x => x.Score)
            .FirstOrDefault();

        if (bestMatch.Entry is null) return null;

        return await _redis.GetCachedResponseAsync(bestMatch.Entry.CacheKey, ct);
    }
}
```

### Cache Invalidation Strategy

| Event | Invalidated Caches |
|-------|-------------------|
| `DocumentIndexed` | Semantic cache for the knowledge base (full invalidation) |
| `WorkspaceUpdated` | Workspace config cache |
| `ApiKeyRevoked` | API key validation cache |
| `UserPermissionsChanged` | User session cache |
| `ModelConfigurationChanged` | Provider routing cache |

---

## 6. Embedding Lifecycle

```
Document Upload
      │
      ▼
  [Parse Phase]
  PDF/DOCX/TXT → plain text extraction
  Preserve: page numbers, headings, tables
      │
      ▼
  [Chunk Phase]
  Apply ChunkingStrategy:
    ├── Fixed: split at N tokens with overlap
    ├── Recursive: split by separators (\n\n → \n → . → space)
    └── Semantic: cluster sentences by meaning
  Output: List<Chunk> with sequence indices
      │
      ▼
  [Embedding Phase]
  Batch chunks (50 per API call)
  → OpenAI text-embedding-3-small
  → Store float[1536] per chunk
  Track: model name, version, tokens used
      │
      ▼
  [Index Phase]
  MongoDB Atlas Vector Search index updated
  Document status → Indexed
  KnowledgeBase statistics updated
      │
      ▼
  [Retrieval Phase]
  Query embedding generated on demand
  cosine similarity search (HNSW)
  Top-K results with relevance scores
      │
      ▼
  [Re-index Phase] (triggered by document update)
  Old chunks deleted
  New chunks created
  Re-embedding with current model
  Atomic swap: old index → new index
```

### Embedding Model Version Management

```csharp
// When embedding model changes for a knowledge base:
// 1. Mark KB as "ReIndexRequired"
// 2. Async job re-generates all embeddings with new model
// 3. New embeddings stored alongside old (parallel index)
// 4. Once complete, swap active index, delete old embeddings
// 5. This ensures zero-downtime re-indexing

public record EmbeddingModelMigration(
    KnowledgeBaseId KnowledgeBaseId,
    string OldModelName,
    string NewModelName,
    int TotalChunks,
    int ProcessedChunks,
    MigrationStatus Status
);
```

---

## 7. Data Partitioning and Isolation

### Workspace Isolation

Every collection includes `workspaceId` as a shard key candidate and required filter:

```csharp
// All repository queries MUST include workspaceId filter
// Enforced via repository base class

public abstract class WorkspaceScopedRepository<TDocument>
{
    protected IMongoCollection<TDocument> GetCollection() => _collection;

    protected FilterDefinition<TDocument> BuildWorkspaceFilter(Guid workspaceId) =>
        Builders<TDocument>.Filter.Eq("workspaceId", workspaceId.ToString());
}
```

### MongoDB Sharding Strategy (Production)

For high-scale deployments, collections are sharded:

| Collection | Shard Key | Rationale |
|-----------|-----------|-----------|
| `embeddings.chunks` | `{ workspaceId, knowledgeBaseId }` | Keeps KB data co-located |
| `conversations.messages` | `{ conversationId }` | Conversation data stays together |
| `observability.token_usage` | `{ workspaceId, recordedAt }` | Time-range queries per workspace |

---

## 8. Data Retention and Archival

### Retention Policies

| Collection | Default TTL | Archival Strategy |
|-----------|------------|-------------------|
| `conversations.messages` | 90 days (configurable) | Archive to cold storage |
| `observability.token_usage` | 90 days | Aggregate to monthly summaries |
| `identity.refresh_tokens` | 7 days + auto-expire | None (hard delete) |
| `identity.api_keys` | On expiry | Soft delete (status=Expired) |
| `kb.documents` | Until deleted | Soft delete + object storage cleanup |
| `embeddings.chunks` | Until document deleted | Hard delete with document |

### GDPR Compliance

```csharp
// User data deletion cascade (GDPR "Right to Erasure")
public class DeleteUserDataCommand : ICommand
{
    public Guid UserId { get; init; }
    public Guid WorkspaceId { get; init; }
}

// Handler executes:
// 1. Anonymize conversations (replace userId with "deleted-user")
// 2. Delete user identity record
// 3. Revoke all refresh tokens and API keys
// 4. Publish UserDataDeletedEvent for downstream cleanup
// 5. Add deletion record to audit log
```
