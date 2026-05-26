# Contributing to NexusAI Platform

Thank you for your interest in contributing! This guide covers how to set up your development environment, the branching strategy, code standards, and the pull request process.

---

## Table of Contents

- [Development Prerequisites](#development-prerequisites)
- [Local Setup](#local-setup)
- [Project Structure](#project-structure)
- [Development Workflow](#development-workflow)
- [Code Standards](#code-standards)
- [Testing Requirements](#testing-requirements)
- [Pull Request Process](#pull-request-process)

---

## Development Prerequisites

| Tool | Version | Install |
|------|---------|---------|
| .NET SDK | 9.0+ | [dotnet.microsoft.com](https://dotnet.microsoft.com/download) |
| Go | 1.23+ | [go.dev](https://go.dev/dl/) |
| Docker Desktop | Latest | [docker.com](https://www.docker.com/products/docker-desktop/) |
| Node.js | 20+ LTS | [nodejs.org](https://nodejs.org/) |
| Git | 2.40+ | [git-scm.com](https://git-scm.com/) |

**Optional (for local AI without API costs):**
- [Ollama](https://ollama.ai/) — Run LLMs locally (llama3.2, nomic-embed-text)

---

## Local Setup

### 1. Clone the repository

```bash
git clone https://github.com/your-org/nexusai-platform.git
cd "NexusAI Platform"
```

### 2. Configure environment variables

```bash
cp .env.example .env
```

Edit `.env` and set:
- `OPENAI_API_KEY` — your OpenAI key, **OR** set `DEFAULT_LLM_PROVIDER=ollama` to use Ollama free
- `JWT_SECRET_KEY` — generate with `openssl rand -base64 64`

### 3. Start infrastructure services

```bash
# Start MongoDB, Redis, Prometheus, Grafana, Jaeger
docker compose -f infra/docker/docker-compose.yml up -d mongodb redis jaeger prometheus grafana
```

### 4. (Optional) Start Ollama for free local AI

```bash
ollama pull llama3.2
ollama pull nomic-embed-text
ollama serve
```

### 5. Run the .NET API

```bash
cd src/NexusAI.API
dotnet run
# API available at http://localhost:5000
# Swagger UI at http://localhost:5000/swagger
```

### 6. Run the Go streaming service

```bash
cd services/nexus-stream
go run ./cmd/server
# Stream service available at http://localhost:5001
```

### 7. Run the frontend (optional)

```bash
cd frontend
npm install
npm run dev
# Frontend at http://localhost:3000
```

---

## Development Workflow

### Branching Strategy

```
main           ← Production-ready code; protected; CI required to pass
develop        ← Integration branch; staging deployment
feature/xxx    ← Feature branches from develop
fix/xxx        ← Bug fix branches from develop
chore/xxx      ← Tooling/config changes
```

### Creating a Feature Branch

```bash
git checkout develop
git pull origin develop
git checkout -b feature/your-feature-name
```

### Commit Messages

Follow [Conventional Commits](https://www.conventionalcommits.org/):

```
feat(knowledge-base): add document archiving capability
fix(embeddings): handle empty chunk list in vector search
test(identity): add integration tests for JWT refresh flow
chore(ci): update Trivy action to v0.50
docs(rag): document semantic cache eviction strategy
refactor(shared-kernel): extract Result<T> to separate file
```

---

## Code Standards

### .NET

- **Nullable reference types** enabled — no `!` suppressions without comment
- **`Result<T>` pattern** for expected failures — no exceptions for control flow
- **No direct infrastructure references from Domain** — enforced by architecture tests
- **Async all the way** — no `.Result` or `.Wait()` blocking calls
- **CancellationToken** propagated through all async methods

```csharp
// ✅ Good
public async Task<Result<DocumentDto>> Handle(
    UploadDocumentCommand command, 
    CancellationToken ct)
{
    var kb = await _repo.FindByIdAsync(command.KnowledgeBaseId, ct);
    if (kb is null)
        return Result.Failure<DocumentDto>(Errors.KnowledgeBase.NotFound);
    
    // ...
    return Result.Success(dto);
}

// ❌ Bad
public DocumentDto Handle(UploadDocumentCommand command)
{
    var kb = _repo.FindByIdAsync(command.KnowledgeBaseId).Result; // blocks!
    if (kb is null) throw new Exception("not found"); // exception for control flow
    // ...
}
```

### Go

- **`golangci-lint`** must pass with project `.golangci.yml` config
- **Error wrapping** with `fmt.Errorf("context: %w", err)`
- **Context propagation** — all functions accepting I/O take `ctx context.Context` as first arg
- **No goroutine leaks** — all goroutines have exit conditions and are tracked
- **Table-driven tests** for unit tests

---

## Testing Requirements

Before submitting a PR, ensure:

```bash
# .NET — all tests pass
dotnet test NexusAI.sln

# Go — tests pass with race detector
cd services/nexus-stream && go test -race ./...

# Architecture tests
dotnet test tests/architecture/

# Linting
dotnet format --verify-no-changes
cd services/nexus-stream && golangci-lint run
```

**Coverage requirements:**
- Domain layer: 95% minimum
- Application layer: 85% minimum

---

## Pull Request Process

1. **Ensure all tests pass** locally before opening a PR
2. **Target `develop`** branch (not `main` directly)
3. **PR title** follows Conventional Commits format
4. **PR description** includes:
   - What changed and why
   - How to test it
   - Screenshots for UI changes
5. **Architecture tests** must pass — no new dependency rule violations
6. **At least one reviewer** approval required before merge
7. **Squash merge** preferred to keep history clean

---

## Service URLs (Local Dev)

| Service | URL |
|---------|-----|
| NexusAI API | http://localhost:5000 |
| Swagger UI | http://localhost:5000/swagger |
| NexusStream | http://localhost:5001 |
| Frontend | http://localhost:3000 |
| MongoDB | mongodb://localhost:27017 |
| Redis | redis://localhost:6379 |
| Prometheus | http://localhost:9090 |
| Grafana | http://localhost:3001 (admin/admin) |
| Jaeger UI | http://localhost:16686 |
