# System Architecture — NexusAI Platform

## Table of Contents

1. [Architecture Overview](#1-architecture-overview)
2. [C4 Model — Level 1: System Context](#2-c4-model--level-1-system-context)
3. [C4 Model — Level 2: Container Diagram](#3-c4-model--level-2-container-diagram)
4. [C4 Model — Level 3: Component Diagrams](#4-c4-model--level-3-component-diagrams)
5. [Sequence Diagrams](#5-sequence-diagrams)
6. [Event Flow Diagrams](#6-event-flow-diagrams)
7. [Infrastructure Architecture](#7-infrastructure-architecture)
8. [Network Architecture](#8-network-architecture)

---

## 1. Architecture Overview

NexusAI Platform uses a **Modular Monolith** as the primary deployment unit, supplemented by a dedicated **Go Streaming Service** for high-performance AI workloads. The architecture follows Clean Architecture within each module, with DDD principles governing the domain model.

### Key Architectural Layers

```
┌─────────────────────────────────────────────────────────────────────┐
│                     Presentation Layer                              │
│          REST API · SignalR · Swagger · Health Checks               │
├─────────────────────────────────────────────────────────────────────┤
│                    Application Layer (CQRS)                         │
│        Commands · Queries · Event Handlers · Pipelines              │
├─────────────────────────────────────────────────────────────────────┤
│                      Domain Layer (DDD)                             │
│    Aggregates · Entities · Value Objects · Domain Events            │
├─────────────────────────────────────────────────────────────────────┤
│                   Infrastructure Layer                              │
│   MongoDB · Redis · OpenAI · Ollama · OpenTelemetry · Workers       │
└─────────────────────────────────────────────────────────────────────┘
```

---

## 2. C4 Model — Level 1: System Context

```plantuml
@startuml NexusAI-C4-Level1-SystemContext

!include https://raw.githubusercontent.com/plantuml-stdlib/C4-PlantUML/master/C4_Context.puml

LAYOUT_WITH_LEGEND()

title NexusAI Platform — System Context Diagram

Person(aiEngineer, "AI Engineer", "Builds and manages\nRAG pipelines and\nprompt templates")
Person(endUser, "Knowledge Worker", "Asks questions and\ngets AI-powered answers\nfrom company documents")
Person(platformAdmin, "Platform Administrator", "Manages workspaces,\nusers, quotas, and\nintegrations")
Person(developer, "Application Developer", "Integrates NexusAI\ncapabilities via REST API\ninto existing applications")

System(nexusAI, "NexusAI Platform", "Enterprise AI platform providing\nRAG pipelines, multi-LLM orchestration,\nsemantic search, and conversational AI")

System_Ext(openAI, "OpenAI API", "GPT-4o, text-embedding-3\nLLM and embedding generation")
System_Ext(ollama, "Ollama", "Local LLM inference\n(Llama, Mistral, etc.)")
System_Ext(azureOpenAI, "Azure OpenAI", "Enterprise OpenAI\nwith data residency")
System_Ext(objectStorage, "Object Storage", "Document file storage\n(S3-compatible / Azure Blob)")
System_Ext(smtp, "Email Service", "Transactional emails\n(SendGrid / SMTP)")

Rel(aiEngineer, nexusAI, "Manages pipelines,\nprompts, knowledge bases", "HTTPS/REST")
Rel(endUser, nexusAI, "Queries knowledge base,\nchat interface", "HTTPS/REST, WebSocket")
Rel(platformAdmin, nexusAI, "Admin operations,\nmonitoring dashboard", "HTTPS/REST")
Rel(developer, nexusAI, "Integrates AI features\nvia API", "HTTPS/REST")

Rel(nexusAI, openAI, "LLM inference,\nembedding generation", "HTTPS")
Rel(nexusAI, ollama, "Local LLM inference", "HTTP")
Rel(nexusAI, azureOpenAI, "Enterprise LLM", "HTTPS")
Rel(nexusAI, objectStorage, "Store/retrieve\ndocument files", "HTTPS")
Rel(nexusAI, smtp, "Send notifications\nand alerts", "HTTPS")

@enduml
```

---

## 3. C4 Model — Level 2: Container Diagram

```plantuml
@startuml NexusAI-C4-Level2-Containers

!include https://raw.githubusercontent.com/plantuml-stdlib/C4-PlantUML/master/C4_Container.puml

LAYOUT_WITH_LEGEND()

title NexusAI Platform — Container Diagram

Person(user, "User", "AI Engineer, Knowledge Worker,\nor Application Developer")

System_Boundary(nexusAI, "NexusAI Platform") {

    Container(frontend, "Developer Portal", "Next.js 14", "Web application providing\nAPI playground, chat UI,\nknowledge base management,\nand admin dashboard")

    Container(apiGateway, "NexusAI API", "ASP.NET Core .NET 9", "Modular Monolith hosting all\nbusiness modules. REST API,\nSignalR, JWT auth middleware,\nrate limiting, Swagger")

    Container(goStream, "NexusStream Service", "Go 1.23", "High-performance streaming service.\nToken streaming via SSE,\nasync AI job workers,\nsemantic cache operations")

    ContainerDb(mongodb, "MongoDB Atlas", "MongoDB 7.x", "Primary data store.\nCollections per module.\nAtlas Vector Search for\nembedding similarity queries")

    ContainerDb(redis, "Redis", "Redis 7.x", "Semantic cache,\npub/sub events,\nrate limit counters,\nsession storage,\nRedis Streams for jobs")

    Container(otelCollector, "OpenTelemetry Collector", "OTEL Collector", "Receives traces, metrics, and\nlogs from all services.\nExports to Prometheus and Jaeger")

    Container(prometheus, "Prometheus", "Prometheus 2.x", "Metrics storage and\nalerting rules")

    Container(grafana, "Grafana", "Grafana 10.x", "Metrics dashboards,\nAI cost monitoring,\nlatency analysis")

    Container(jaeger, "Jaeger", "Jaeger 1.x", "Distributed tracing\nUI and storage")
}

System_Ext(openAI, "OpenAI API", "External LLM provider")
System_Ext(ollama, "Ollama", "Local LLM service")

Rel(user, frontend, "Uses", "HTTPS")
Rel(user, apiGateway, "API calls", "HTTPS/REST, WebSocket")

Rel(frontend, apiGateway, "API requests", "HTTPS/REST")

Rel(apiGateway, goStream, "Streaming requests,\nasync job dispatch", "HTTP/gRPC")
Rel(apiGateway, mongodb, "Read/write domain data", "MongoDB Wire Protocol")
Rel(apiGateway, redis, "Cache reads/writes,\nevent publishing", "Redis Protocol")

Rel(goStream, openAI, "LLM streaming calls", "HTTPS/SSE")
Rel(goStream, ollama, "Local LLM streaming", "HTTP/SSE")
Rel(goStream, redis, "Job queue consumption,\nsemantic cache", "Redis Protocol")
Rel(goStream, mongodb, "Read vector index,\nwrite job results", "MongoDB Wire Protocol")

Rel(apiGateway, otelCollector, "Traces, metrics, logs", "OTLP/gRPC")
Rel(goStream, otelCollector, "Traces, metrics, logs", "OTLP/gRPC")

Rel(otelCollector, prometheus, "Metrics export", "Prometheus remote write")
Rel(otelCollector, jaeger, "Trace export", "Jaeger Thrift/OTLP")
Rel(prometheus, grafana, "Metrics query", "PromQL")
Rel(jaeger, grafana, "Trace data", "Jaeger API")

@enduml
```

---

## 4. C4 Model — Level 3: Component Diagrams

### 4.1 API Gateway Layer Components

```plantuml
@startuml NexusAI-C4-Level3-ApiGateway

!include https://raw.githubusercontent.com/plantuml-stdlib/C4-PlantUML/master/C4_Component.puml

LAYOUT_WITH_LEGEND()

title NexusAI API — Component Diagram

Container_Boundary(apiGateway, "NexusAI API (ASP.NET Core)") {

    Component(authMiddleware, "Auth Middleware", "ASP.NET Core Middleware", "JWT validation, API key resolution,\nuser context injection")

    Component(rateLimiter, "Rate Limiter", "ASP.NET Core Rate Limiting", "Per-user, per-workspace,\nper-endpoint rate limits")

    Component(identityController, "Identity Controller", "Minimal API / Controller", "Register, login, token refresh,\nAPI key management endpoints")

    Component(knowledgeBaseController, "Knowledge Base Controller", "Minimal API / Controller", "CRUD for knowledge bases\nand document upload endpoints")

    Component(conversationController, "Conversation Controller", "Minimal API / Controller", "Conversation and message\nmanagement endpoints")

    Component(streamingHub, "Streaming Hub", "SignalR Hub", "Real-time message streaming\nto web clients")

    Component(aiController, "AI Orchestration Controller", "Minimal API / Controller", "Pipeline execution,\nRAG query endpoints")

    Component(promptController, "Prompt Management Controller", "Minimal API / Controller", "Template CRUD,\nrender and test endpoints")

    Component(identityModule, "Identity Module", "Module Facade", "User, workspace, auth business logic")
    Component(kbModule, "Knowledge Base Module", "Module Facade", "Document and KB business logic")
    Component(conversationModule, "Conversation Module", "Module Facade", "Conversation state management")
    Component(aiModule, "AI Orchestration Module", "Module Facade", "Pipeline and LLM orchestration")
    Component(promptModule, "Prompt Management Module", "Module Facade", "Template management")
    Component(embeddingsModule, "Embeddings Module", "Module Facade", "Chunk and vector management")
}

Rel(authMiddleware, identityModule, "Validate token/API key")
Rel(identityController, identityModule, "Dispatches commands/queries")
Rel(knowledgeBaseController, kbModule, "Dispatches commands/queries")
Rel(conversationController, conversationModule, "Dispatches commands/queries")
Rel(aiController, aiModule, "Dispatches commands/queries")
Rel(promptController, promptModule, "Dispatches commands/queries")
Rel(streamingHub, aiModule, "Streaming pipeline requests")
Rel(aiModule, embeddingsModule, "Vector search requests")
Rel(aiModule, kbModule, "KB configuration lookup")
Rel(aiModule, conversationModule, "Conversation context lookup")
Rel(aiModule, promptModule, "Template resolution")

@enduml
```

### 4.2 AI Orchestration Module Components

```plantuml
@startuml NexusAI-C4-Level3-AIOrchestration

!include https://raw.githubusercontent.com/plantuml-stdlib/C4-PlantUML/master/C4_Component.puml

title AI Orchestration Module — Component Diagram

Container_Boundary(aiOrch, "AI Orchestration Module") {

    Component(ragHandler, "RAG Pipeline Handler", "CQRS Command Handler", "Orchestrates the full\nRetrieve-Augment-Generate cycle")

    Component(retrievalService, "Retrieval Service", "Domain Service", "Generates query embedding,\nperforms vector search,\nre-ranks results")

    Component(contextAssembly, "Context Assembly Service", "Domain Service", "Assembles prompt from:\nretrieved chunks + conversation history\n+ system prompt template")

    Component(providerRouter, "Provider Router", "Domain Service", "Selects LLM provider based on\nrouting rules, health, cost")

    Component(semanticCache, "Semantic Cache Service", "Application Service", "Check/write semantic cache\nbefore/after LLM calls")

    Component(openAIProvider, "OpenAI Provider", "Infrastructure Adapter", "OpenAI API client\nwith retry and timeout")

    Component(ollamaProvider, "Ollama Provider", "Infrastructure Adapter", "Ollama API client\nfor local inference")

    Component(streamDispatcher, "Stream Dispatcher", "Infrastructure", "Dispatches streaming requests\nto Go NexusStream service")

    Component(pipelineRepo, "Pipeline Repository", "Infrastructure", "MongoDB pipeline\nconfiguration storage")
}

Rel(ragHandler, retrievalService, "1. Retrieve relevant chunks")
Rel(ragHandler, semanticCache, "0. Check cache first")
Rel(ragHandler, contextAssembly, "2. Assemble context")
Rel(ragHandler, providerRouter, "3. Select provider")
Rel(ragHandler, streamDispatcher, "4a. Streaming requests")
Rel(ragHandler, openAIProvider, "4b. Non-streaming OpenAI")
Rel(ragHandler, ollamaProvider, "4b. Non-streaming Ollama")
Rel(ragHandler, semanticCache, "5. Cache response")

@enduml
```

---

## 5. Sequence Diagrams

### 5.1 RAG Pipeline Execution (Streaming)

```plantuml
@startuml NexusAI-Sequence-RagStreaming

title RAG Pipeline — Streaming Response Sequence

actor "Client App" as client
participant "NexusAI API\n(ASP.NET Core)" as api
participant "Auth Middleware" as auth
participant "AI Orchestration\nModule" as aiOrch
participant "Embeddings\nModule" as embeddings
participant "Semantic Cache\n(Redis)" as cache
participant "NexusStream\n(Go Service)" as goStream
participant "OpenAI API" as openai
participant "MongoDB Atlas\nVector Search" as mongodb
participant "Conversation\nModule" as conversation

client -> api : POST /api/v1/conversations/{id}/messages\n{"query": "What is our refund policy?", "stream": true}
api -> auth : Validate JWT token
auth --> api : UserContext { userId, workspaceId, permissions }

api -> aiOrch : Handle(RunRagPipelineCommand)
aiOrch -> cache : CheckSemanticCache(queryEmbedding)
cache --> aiOrch : Cache Miss

aiOrch -> embeddings : GenerateQueryEmbedding(query)
embeddings -> openai : POST /embeddings\n{"input": "What is our refund policy?", "model": "text-embedding-3-small"}
openai --> embeddings : float[1536] vector
embeddings --> aiOrch : QueryEmbedding

aiOrch -> mongodb : VectorSearch(queryVector, knowledgeBaseId, topK=5)
mongodb --> aiOrch : List<SearchHit> [chunk1, chunk2, chunk3...]

aiOrch -> conversation : GetRecentMessages(conversationId, windowSize=10)
conversation --> aiOrch : List<Message> [history]

aiOrch -> aiOrch : AssembleContextWindow\n(chunks + history + systemPrompt)

aiOrch -> goStream : POST /stream/rag\n{prompt, modelConfig, conversationId}

goStream -> openai : POST /chat/completions\n{"stream": true, "messages": [...]}
openai --> goStream : SSE Token Stream

loop For each token chunk
    goStream --> client : SSE: data: {"token": "...", "done": false}
end

goStream --> client : SSE: data: {"token": "", "done": true, "usage": {...}}

goStream -> aiOrch : OnStreamComplete(response, tokenUsage)
aiOrch -> cache : StoreSemanticCache(query, response, embedding)
aiOrch -> conversation : SaveMessage(assistantMessage, citations)

@enduml
```

### 5.2 Document Ingestion Pipeline

```plantuml
@startuml NexusAI-Sequence-DocumentIngestion

title Document Ingestion Pipeline Sequence

actor "User" as user
participant "NexusAI API" as api
participant "Knowledge Base\nModule" as kb
participant "Object Storage" as storage
participant "Redis Streams" as redis
participant "Ingestion Worker\n(Background Service)" as worker
participant "Embeddings\nModule" as embeddings
participant "OpenAI API" as openai
participant "MongoDB Atlas" as mongodb

user -> api : POST /api/v1/knowledge-bases/{id}/documents\n(multipart: file.pdf)
api -> kb : Handle(UploadDocumentCommand)
kb -> storage : StoreFile(stream, key)
storage --> kb : StoragePath
kb -> mongodb : SaveDocument(document, status=Pending)
kb -> redis : Publish(nexusai:jobs:ingestion, {documentId, kbId})
kb --> api : 202 Accepted { documentId, jobId }
api --> user : 202 Accepted

redis --> worker : Consume job message

worker -> mongodb : UpdateStatus(documentId, Processing)
worker -> storage : DownloadFile(storagePath)
worker -> worker : ParseDocument(PDF → text)
worker -> worker : ChunkText(strategy=Recursive, chunkSize=512, overlap=64)
worker -> mongodb : SaveChunks(List<Chunk>, status=NotEmbedded)

loop Batch (50 chunks per request)
    worker -> openai : POST /embeddings\n{"input": [chunk1, chunk2, ...50], "model": "text-embedding-3-small"}
    openai --> worker : float[50][1536] vectors
    worker -> mongodb : UpdateChunks(embeddings, status=Embedded)
end

worker -> mongodb : UpdateDocument(status=Indexed, chunkCount, tokenCount)
worker -> redis : Publish(nexusai:events, DocumentIndexedEvent)

@enduml
```

### 5.3 Authentication Flow

```plantuml
@startuml NexusAI-Sequence-Auth

title JWT Authentication Flow

actor "Client" as client
participant "NexusAI API" as api
participant "Identity Module" as identity
participant "MongoDB" as mongodb
participant "Redis" as redis

== Login ==
client -> api : POST /api/v1/auth/login\n{"email": "...", "password": "..."}
api -> identity : Handle(LoginCommand)
identity -> mongodb : FindUserByEmail(email)
mongodb --> identity : User aggregate
identity -> identity : VerifyPasswordHash(password, hash)
identity -> identity : GenerateAccessToken(user, exp=15min)
identity -> identity : GenerateRefreshToken(user, exp=7days)
identity -> mongodb : SaveRefreshToken(hashedToken, userId)
identity -> redis : SetUserSession(userId, context, ttl=15min)
identity --> api : LoginResult { accessToken, refreshToken, expiresIn }
api --> client : 200 OK { access_token, refresh_token, expires_in }

== Authenticated Request ==
client -> api : GET /api/v1/knowledge-bases\nAuthorization: Bearer {accessToken}
api -> api : ValidateJWT(token)
api -> redis : GetUserSession(userId)

alt Session cached
    redis --> api : UserContext
else Cache miss
    api -> mongodb : LoadUserContext(userId)
    mongodb --> api : UserContext
    api -> redis : CacheUserContext(userId, context, ttl=15min)
end

api -> api : CheckPermission(context, "knowledge-base:read")
api --> client : 200 OK { knowledge_bases: [...] }

== Token Refresh ==
client -> api : POST /api/v1/auth/refresh\n{"refresh_token": "..."}
api -> identity : Handle(RefreshTokenCommand)
identity -> identity : HashToken(refreshToken)
identity -> mongodb : FindRefreshToken(hash)
identity -> identity : ValidateNotExpired, NotRevoked
identity -> identity : GenerateNewAccessToken()
identity -> identity : RotateRefreshToken()
identity -> mongodb : UpdateRefreshToken(oldRevoked, newToken)
identity --> api : TokenResult { newAccessToken, newRefreshToken }
api --> client : 200 OK { access_token, refresh_token }

@enduml
```

---

## 6. Event Flow Diagrams

### 6.1 Internal Domain Event Flow

```plantuml
@startuml NexusAI-EventFlow

title Internal Domain Event Flow

participant "Knowledge Base\nModule" as kb
participant "In-Process\nEvent Bus (MediatR)" as bus
participant "Embeddings\nModule" as emb
participant "Observability\nModule" as obs
participant "Redis Streams\n(Outbox)" as redis
participant "Embedding Worker" as worker

kb -> kb : Document.MarkAsIndexed()
kb -> bus : RaiseDomainEvent(DocumentIndexedEvent)

bus -> emb : Handle(DocumentIndexedEvent)
note right of emb : Synchronous, same transaction
emb -> emb : Schedule embedding job

bus -> obs : Handle(DocumentIndexedEvent)
note right of obs : Synchronous, record metric
obs -> obs : IncrementDocumentCounter()

kb -> redis : OutboxProcessor publishes\nDocumentIndexedEvent to Stream
note right of redis : After transaction commits\n(guaranteed delivery)

redis -> worker : EmbeddingJobWorker consumes
worker -> worker : Process chunks in batches
worker -> emb : EmbeddingsGenerated event

@enduml
```

### 6.2 Cross-Service Event Flow

```plantuml
@startuml NexusAI-CrossServiceEventFlow

title Cross-Service Event Flow (API ↔ Go Stream Service)

participant "ASP.NET Core API" as api
participant "Redis Streams" as redis
participant "Go NexusStream" as goStream
participant "OpenAI" as openai

== Async Job Dispatch ==
api -> redis : XADD nexusai:jobs:ai-pipeline\n{jobId, type, payload}
redis --> api : Job accepted
api --> api : Return jobId to caller

goStream -> redis : XREADGROUP nexusai:jobs:ai-pipeline
redis --> goStream : Job message
goStream -> openai : Execute AI pipeline
openai --> goStream : Response
goStream -> redis : XADD nexusai:events:job-completed\n{jobId, result, tokenUsage}
goStream -> redis : XACK nexusai:jobs:ai-pipeline jobId

api -> redis : XREAD nexusai:events:job-completed (polling or push via pub/sub)
redis --> api : Job result
api -> api : Update conversation, notify client via SignalR

@enduml
```

---

## 7. Infrastructure Architecture

### Local Development Stack

```yaml
Services:
  - nexusai-api       (ASP.NET Core .NET 9)    port 5000
  - nexus-stream      (Go 1.23)                port 8080
  - frontend          (Next.js 14)             port 3000
  - mongodb           (MongoDB 7)              port 27017
  - redis             (Redis 7)                port 6379
  - otel-collector    (OpenTelemetry)          port 4317 (gRPC), 4318 (HTTP)
  - prometheus        (Prometheus 2.x)         port 9090
  - grafana           (Grafana 10.x)           port 3001
  - jaeger            (Jaeger all-in-one)      port 16686 (UI), 14268 (collector)
  - ollama            (Ollama)                 port 11434
```

### Production Kubernetes Architecture

```
Production Cluster
├── Namespaces
│   ├── nexusai-prod          (application workloads)
│   ├── nexusai-monitoring    (observability stack)
│   └── nexusai-infra         (redis, auxiliary services)
│
├── Deployments (nexusai-prod)
│   ├── nexusai-api           (3 replicas min, HPA enabled)
│   └── nexus-stream          (2 replicas min, HPA enabled)
│
├── StatefulSets (nexusai-infra)
│   └── redis-cluster         (3 node Redis Cluster)
│
├── External Services
│   └── MongoDB Atlas         (managed, private endpoint)
│
└── Ingress
    └── NGINX Ingress Controller + cert-manager (TLS)
```

---

## 8. Network Architecture

```
Internet
    │
    ▼
┌─────────────────────────┐
│   Cloud Load Balancer   │
│   (HTTPS Termination)   │
└─────────────────────────┘
    │
    ▼
┌─────────────────────────┐
│   NGINX Ingress         │
│   (Rate Limiting,       │
│    SSL Redirect,        │
│    Path Routing)        │
└─────────────────────────┘
    │           │
    ▼           ▼
┌──────┐   ┌──────────┐
│  API │   │ Go Stream│
│ Pod  │   │  Pod     │
│ (x3) │   │  (x2)    │
└──────┘   └──────────┘
    │           │
    └─────┬─────┘
          │ (Private Network / VPC)
    ┌─────┴─────────────────┐
    │                       │
    ▼                       ▼
┌──────────┐         ┌──────────┐
│  Redis   │         │ MongoDB  │
│ Cluster  │         │  Atlas   │
│ (Private)│         │(Managed) │
└──────────┘         └──────────┘
```

### Security Zones

| Zone | Components | Access |
|------|-----------|--------|
| **Public DMZ** | Load Balancer, NGINX Ingress | Internet-facing |
| **Application Zone** | API Pods, Go Stream Pods | Internal only (no direct public access) |
| **Data Zone** | Redis Cluster | Application Zone only |
| **External Data Zone** | MongoDB Atlas | Private endpoint (no public internet) |
| **Monitoring Zone** | Prometheus, Grafana, Jaeger | Internal / VPN access only |
