# NexusAI Platform

<div align="center">

![NexusAI Platform](https://img.shields.io/badge/NexusAI-Platform-6366f1?style=for-the-badge&logo=openai&logoColor=white)
![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![Go](https://img.shields.io/badge/Go-1.23-00ADD8?style=for-the-badge&logo=go&logoColor=white)
![MongoDB](https://img.shields.io/badge/MongoDB-Atlas-47A248?style=for-the-badge&logo=mongodb&logoColor=white)
![Redis](https://img.shields.io/badge/Redis-7.x-DC382D?style=for-the-badge&logo=redis&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?style=for-the-badge&logo=docker&logoColor=white)
![Kubernetes](https://img.shields.io/badge/Kubernetes-Ready-326CE5?style=for-the-badge&logo=kubernetes&logoColor=white)

**Enterprise-grade AI Platform with RAG Pipelines, Multi-LLM Orchestration, and Semantic Search**

[Architecture Docs](./docs/04-system-architecture.md) · [API Reference](./docs/api-reference.md) · [Roadmap](./docs/14-development-roadmap.md) · [Contributing](./CONTRIBUTING.md)

</div>

---

## Overview

NexusAI Platform is a **production-grade, modular enterprise AI platform** built with a Modular Monolith architecture following Domain-Driven Design (DDD) principles. It enables organizations to build, deploy, and manage intelligent AI applications at scale.

The platform provides:

- 📄 **Document Intelligence** — Upload, parse, chunk, and index enterprise documents
- 🧠 **RAG Pipelines** — Retrieval-Augmented Generation with semantic search over MongoDB Atlas Vector Search
- 🤖 **Multi-LLM Orchestration** — Unified abstraction over OpenAI, Ollama, Azure OpenAI, and more
- 💬 **Contextual Conversations** — Long-running, memory-aware AI conversations
- ⚡ **High-Performance Streaming** — Go-powered token streaming and async AI job execution
- 🔍 **Semantic Cache** — Redis-based semantic caching to reduce LLM costs
- 📊 **Full Observability** — OpenTelemetry, Prometheus, Grafana, structured logging
- 🔐 **Enterprise Security** — JWT/RBAC, prompt injection mitigation, API rate limiting
- 🏗️ **Future-Ready** — Designed for microservices extraction and multi-tenant SaaS

---

## Architecture Summary

```
┌─────────────────────────────────────────────────────────────────────┐
│                        NexusAI Platform                             │
│                                                                     │
│  ┌─────────────┐    ┌──────────────────────────────────────────┐   │
│  │   Frontend   │    │           ASP.NET Core API               │   │
│  │  (Next.js)  │───▶│         (API Gateway Layer)              │   │
│  └─────────────┘    │                                          │   │
│                     │  ┌────────┐ ┌──────────┐ ┌───────────┐  │   │
│                     │  │Identity│ │    AI    │ │Knowledge  │  │   │
│                     │  │Module  │ │Orchestr. │ │Base Module│  │   │
│                     │  └────────┘ └──────────┘ └───────────┘  │   │
│                     │  ┌──────────┐ ┌────────┐ ┌───────────┐  │   │
│                     │  │Embedding │ │Convers.│ │  Prompt   │  │   │
│                     │  │  Module  │ │Module  │ │  Mgmt     │  │   │
│                     │  └──────────┘ └────────┘ └───────────┘  │   │
│                     │         Shared Kernel / Building Blocks   │   │
│                     └──────────────────────────────────────────┘   │
│                              │ Internal Events                      │
│  ┌───────────────┐           ▼                                      │
│  │  Go Streaming │    ┌─────────────┐    ┌──────────────────────┐  │
│  │   Service     │◀───│   Redis     │    │   MongoDB Atlas      │  │
│  │  (NexusStream)│    │  (Cache +   │    │   (Collections +     │  │
│  └───────────────┘    │   Events)   │    │   Vector Search)     │  │
│                       └─────────────┘    └──────────────────────┘  │
└─────────────────────────────────────────────────────────────────────┘
```

---

## Technology Stack

| Layer | Technology | Purpose |
|-------|-----------|---------|
| **API** | ASP.NET Core (.NET 9) | REST API, SignalR, Middleware |
| **Streaming** | Go 1.23 | High-perf AI streaming, async jobs |
| **Primary DB** | MongoDB Atlas | Document store, vector search |
| **Cache/Events** | Redis 7 | Semantic cache, pub/sub, session |
| **AI Providers** | OpenAI, Ollama, Azure OpenAI | Multi-LLM abstraction |
| **Observability** | OpenTelemetry + Prometheus + Grafana | Metrics, tracing, dashboards |
| **Containerization** | Docker + Docker Compose | Local dev, staging |
| **Orchestration** | Kubernetes (Helm charts) | Production deployment |
| **CI/CD** | GitHub Actions | Build, test, deploy pipelines |
| **Frontend** | Next.js 14 (App Router) | Developer portal, playground |

---

## Quick Start

### Prerequisites

- Docker Desktop 4.x+
- .NET 9 SDK
- Go 1.23+
- Node.js 20+
- MongoDB Atlas account (or local Atlas CLI)
- OpenAI API Key (or Ollama running locally)

### Local Development

```bash
# Clone the repository
git clone https://github.com/your-org/nexusai-platform.git
cd nexusai-platform

# Copy environment variables
cp .env.example .env

# Start infrastructure services
docker compose -f infra/docker/docker-compose.infra.yml up -d

# Start the full platform
docker compose up -d

# Access services
# API:          http://localhost:5000
# Swagger:      http://localhost:5000/swagger
# Go Stream:    http://localhost:8080
# Grafana:      http://localhost:3001
# Prometheus:   http://localhost:9090
# Frontend:     http://localhost:3000
```

### Environment Variables

```env
# AI Providers
OPENAI_API_KEY=sk-...
OLLAMA_BASE_URL=http://localhost:11434

# MongoDB
MONGODB_CONNECTION_STRING=mongodb+srv://...
MONGODB_DATABASE_NAME=nexusai

# Redis
REDIS_CONNECTION_STRING=localhost:6379

# JWT
JWT_SECRET=your-256-bit-secret
JWT_ISSUER=nexusai-platform
JWT_AUDIENCE=nexusai-clients

# Observability
OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317
```

---

## Documentation

| Document | Description |
|----------|-------------|
| [Product Vision](./docs/01-product-vision.md) | Vision, goals, personas, use cases |
| [Domain Design](./docs/02-domain-design.md) | DDD, bounded contexts, aggregates |
| [Modular Monolith](./docs/03-modular-monolith-design.md) | Module boundaries, communication |
| [System Architecture](./docs/04-system-architecture.md) | C4 diagrams, containers, components |
| [Data Architecture](./docs/05-data-architecture.md) | MongoDB, Redis, vector search |
| [AI/RAG Architecture](./docs/06-ai-rag-architecture.md) | RAG pipeline, embeddings, caching |
| [Go Service Design](./docs/07-go-service-design.md) | Streaming service, concurrency |
| [Security](./docs/08-security.md) | JWT, RBAC, prompt injection |
| [Observability](./docs/09-observability.md) | Metrics, tracing, logging |
| [Test Strategy](./docs/10-test-strategy.md) | Unit, integration, AI eval tests |
| [DevOps](./docs/11-devops.md) | Docker, Kubernetes, CI/CD |
| [Technical Docs](./docs/12-technical-documentation.md) | ADRs, architectural decisions |
| [Project Structure](./docs/13-project-structure.md) | Full folder structure |
| [Roadmap](./docs/14-development-roadmap.md) | MVP, milestones, priorities |

---

## Project Structure (Top Level)

```
nexusai-platform/
├── src/                          # .NET Backend (Modular Monolith)
│   ├── NexusAI.Api/              # API Gateway Layer (ASP.NET Core host)
│   ├── NexusAI.Modules.Identity/
│   ├── NexusAI.Modules.AIOrchestration/
│   ├── NexusAI.Modules.KnowledgeBase/
│   ├── NexusAI.Modules.Embeddings/
│   ├── NexusAI.Modules.Conversation/
│   ├── NexusAI.Modules.PromptManagement/
│   ├── NexusAI.Modules.Observability/
│   ├── NexusAI.SharedKernel/
│   └── NexusAI.BuildingBlocks/
├── services/
│   └── nexus-stream/             # Go Streaming Service
├── frontend/                     # Next.js Developer Portal
├── infra/
│   ├── docker/
│   ├── kubernetes/
│   └── github-actions/
├── tests/
│   ├── unit/
│   ├── integration/
│   ├── architecture/
│   └── ai-evaluation/
└── docs/
```

---

## Key Architectural Decisions

### Why Modular Monolith?
Chosen over microservices for initial phase to reduce operational complexity while maintaining strong module isolation. The architecture is explicitly designed for future microservices extraction. See [ADR-001](./docs/adr/ADR-001-modular-monolith.md).

### Why DDD?
The AI platform domain is inherently complex with rich business rules. DDD ensures the codebase reflects the business domain, making it maintainable as the platform evolves. See [ADR-002](./docs/adr/ADR-002-ddd.md).

### Why Go for Streaming?
Go's goroutine model and native HTTP/2 streaming capabilities make it ideal for high-throughput token streaming and concurrent AI job processing. See [ADR-003](./docs/adr/ADR-003-go-streaming.md).

### Why MongoDB Atlas Vector Search?
Unified storage for documents and their vector embeddings eliminates the need for a separate vector database, reducing operational overhead while providing production-grade vector search. See [ADR-004](./docs/adr/ADR-004-mongodb-vector.md).

---

## Contributing

See [CONTRIBUTING.md](./CONTRIBUTING.md) for development guidelines, code standards, and pull request process.

---

## License

This project is licensed under the MIT License — see [LICENSE](./LICENSE) for details.

---

<div align="center">
Built with ❤️ as a portfolio-grade enterprise AI platform
</div>
