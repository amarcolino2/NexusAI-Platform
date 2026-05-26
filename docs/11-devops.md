# DevOps & Infrastructure — NexusAI Platform

## Table of Contents

1. [Docker Strategy](#1-docker-strategy)
2. [Docker Compose (Local Dev)](#2-docker-compose-local-dev)
3. [Kubernetes Architecture](#3-kubernetes-architecture)
4. [CI/CD Pipelines](#4-cicd-pipelines)
5. [Environment Strategy](#5-environment-strategy)

---

## 1. Docker Strategy

### Multi-Stage Dockerfiles

#### ASP.NET Core API

```dockerfile
# infra/docker/Dockerfile.api
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["src/NexusAI.API/NexusAI.API.csproj", "src/NexusAI.API/"]
COPY ["src/NexusAI.SharedKernel/NexusAI.SharedKernel.csproj", "src/NexusAI.SharedKernel/"]
# ... all module projects
RUN dotnet restore "src/NexusAI.API/NexusAI.API.csproj"

COPY . .
WORKDIR "/src/src/NexusAI.API"
RUN dotnet publish "NexusAI.API.csproj" \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

# Security: non-root user
RUN addgroup --system --gid 1001 nexusai \
 && adduser --system --uid 1001 --ingroup nexusai nexusai

COPY --from=build --chown=nexusai:nexusai /app/publish .

USER nexusai
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "NexusAI.API.dll"]
```

#### Go NexusStream Service

```dockerfile
# infra/docker/Dockerfile.stream
FROM golang:1.23-alpine AS build
WORKDIR /src

# Dependency layer (cached separately)
COPY services/nexus-stream/go.mod services/nexus-stream/go.sum ./
RUN go mod download

COPY services/nexus-stream/ .
RUN CGO_ENABLED=0 GOOS=linux go build \
    -ldflags="-w -s -X main.Version=${VERSION}" \
    -o /bin/nexus-stream ./cmd/server

FROM gcr.io/distroless/static-debian12 AS runtime
COPY --from=build /bin/nexus-stream /nexus-stream
EXPOSE 8081
ENTRYPOINT ["/nexus-stream"]
```

---

## 2. Docker Compose (Local Dev)

```yaml
# infra/docker/docker-compose.yml
version: '3.9'

services:
  # ── Application Services ────────────────────────────────────────────────
  api:
    build:
      context: ../../
      dockerfile: infra/docker/Dockerfile.api
    image: nexusai/api:${VERSION:-latest}
    ports:
      - "5000:8080"
    environment:
      - ASPNETCORE_ENVIRONMENT=Development
      - MONGODB_CONNECTION_STRING=mongodb://root:rootpassword@mongodb:27017/nexusai?authSource=admin
      - REDIS_CONNECTION_STRING=redis:6379
      - NEXUSSTREAM_BASE_URL=http://stream:8081
      - OPENAI_API_KEY=${OPENAI_API_KEY}
      - JWT_SECRET_KEY=${JWT_SECRET_KEY}
    depends_on:
      mongodb:
        condition: service_healthy
      redis:
        condition: service_healthy
    restart: unless-stopped
    networks: [nexusai]

  stream:
    build:
      context: ../../
      dockerfile: infra/docker/Dockerfile.stream
    image: nexusai/stream:${VERSION:-latest}
    ports:
      - "5001:8081"
    environment:
      - REDIS_URL=redis:6379
      - OPENAI_API_KEY=${OPENAI_API_KEY}
      - API_BASE_URL=http://api:8080
    depends_on:
      redis:
        condition: service_healthy
    restart: unless-stopped
    networks: [nexusai]

  # ── Infrastructure ──────────────────────────────────────────────────────
  mongodb:
    image: mongo:7.0
    ports:
      - "27017:27017"
    environment:
      MONGO_INITDB_ROOT_USERNAME: root
      MONGO_INITDB_ROOT_PASSWORD: rootpassword
      MONGO_INITDB_DATABASE: nexusai
    volumes:
      - mongodb_data:/data/db
      - ./mongo-init.js:/docker-entrypoint-initdb.d/mongo-init.js:ro
    healthcheck:
      test: ["CMD", "mongosh", "--eval", "db.adminCommand('ping')"]
      interval: 10s
      timeout: 5s
      retries: 5
    networks: [nexusai]

  redis:
    image: redis:7-alpine
    command: redis-server --appendonly yes --requirepass redispassword
    ports:
      - "6379:6379"
    volumes:
      - redis_data:/data
    healthcheck:
      test: ["CMD", "redis-cli", "-a", "redispassword", "ping"]
      interval: 10s
      timeout: 3s
      retries: 5
    networks: [nexusai]

  # ── Observability ───────────────────────────────────────────────────────
  prometheus:
    image: prom/prometheus:v2.51.0
    ports:
      - "9090:9090"
    volumes:
      - ./prometheus.yml:/etc/prometheus/prometheus.yml:ro
      - prometheus_data:/prometheus
    networks: [nexusai]

  grafana:
    image: grafana/grafana:10.4.0
    ports:
      - "3001:3000"
    environment:
      GF_SECURITY_ADMIN_PASSWORD: admin
      GF_SECURITY_ADMIN_USER: admin
    volumes:
      - grafana_data:/var/lib/grafana
      - ./grafana/provisioning:/etc/grafana/provisioning:ro
    depends_on: [prometheus]
    networks: [nexusai]

  jaeger:
    image: jaegertracing/all-in-one:1.56
    ports:
      - "16686:16686"    # Jaeger UI
      - "4317:4317"      # OTLP gRPC
      - "4318:4318"      # OTLP HTTP
    environment:
      COLLECTOR_OTLP_ENABLED: "true"
    networks: [nexusai]

  otel-collector:
    image: otel/opentelemetry-collector-contrib:0.98.0
    ports:
      - "4319:4317"
    volumes:
      - ./otel-collector.yml:/etc/otelcol-contrib/config.yaml:ro
    depends_on: [jaeger, prometheus]
    networks: [nexusai]

volumes:
  mongodb_data:
  redis_data:
  prometheus_data:
  grafana_data:

networks:
  nexusai:
    driver: bridge
```

---

## 3. Kubernetes Architecture

### Namespace Strategy

```
nexusai-prod
nexusai-staging
nexusai-monitoring
nexusai-infra
```

### API Deployment

```yaml
# infra/kubernetes/apps/api-deployment.yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: nexusai-api
  namespace: nexusai-prod
  labels:
    app: nexusai-api
    version: "1.0.0"
spec:
  replicas: 3
  strategy:
    type: RollingUpdate
    rollingUpdate:
      maxSurge: 1
      maxUnavailable: 0
  selector:
    matchLabels:
      app: nexusai-api
  template:
    metadata:
      labels:
        app: nexusai-api
      annotations:
        prometheus.io/scrape: "true"
        prometheus.io/port: "8080"
        prometheus.io/path: "/metrics"
    spec:
      serviceAccountName: nexusai-api-sa
      securityContext:
        runAsNonRoot: true
        runAsUser: 1001
        fsGroup: 1001
      containers:
        - name: api
          image: nexusai/api:1.0.0
          ports:
            - containerPort: 8080
          resources:
            requests:
              cpu: "250m"
              memory: "512Mi"
            limits:
              cpu: "1000m"
              memory: "1Gi"
          env:
            - name: ASPNETCORE_ENVIRONMENT
              value: Production
            - name: MONGODB_CONNECTION_STRING
              valueFrom:
                secretKeyRef:
                  name: nexusai-secrets
                  key: mongodb-connection-string
            - name: REDIS_CONNECTION_STRING
              valueFrom:
                secretKeyRef:
                  name: nexusai-secrets
                  key: redis-connection-string
            - name: OPENAI_API_KEY
              valueFrom:
                secretKeyRef:
                  name: nexusai-secrets
                  key: openai-api-key
          livenessProbe:
            httpGet:
              path: /health/live
              port: 8080
            initialDelaySeconds: 30
            periodSeconds: 10
          readinessProbe:
            httpGet:
              path: /health/ready
              port: 8080
            initialDelaySeconds: 10
            periodSeconds: 5
          startupProbe:
            httpGet:
              path: /health/startup
              port: 8080
            failureThreshold: 30
            periodSeconds: 10
```

### Horizontal Pod Autoscaler

```yaml
# infra/kubernetes/apps/api-hpa.yaml
apiVersion: autoscaling/v2
kind: HorizontalPodAutoscaler
metadata:
  name: nexusai-api-hpa
  namespace: nexusai-prod
spec:
  scaleTargetRef:
    apiVersion: apps/v1
    kind: Deployment
    name: nexusai-api
  minReplicas: 3
  maxReplicas: 20
  metrics:
    - type: Resource
      resource:
        name: cpu
        target:
          type: Utilization
          averageUtilization: 70
    - type: Resource
      resource:
        name: memory
        target:
          type: Utilization
          averageUtilization: 80
  behavior:
    scaleUp:
      stabilizationWindowSeconds: 60
      policies:
        - type: Pods
          value: 2
          periodSeconds: 60
    scaleDown:
      stabilizationWindowSeconds: 300
```

### Ingress

```yaml
# infra/kubernetes/apps/ingress.yaml
apiVersion: networking.k8s.io/v1
kind: Ingress
metadata:
  name: nexusai-ingress
  namespace: nexusai-prod
  annotations:
    kubernetes.io/ingress.class: nginx
    cert-manager.io/cluster-issuer: letsencrypt-prod
    nginx.ingress.kubernetes.io/proxy-read-timeout: "3600"
    nginx.ingress.kubernetes.io/proxy-send-timeout: "3600"
    # Enable SSE / streaming
    nginx.ingress.kubernetes.io/proxy-buffering: "off"
    nginx.ingress.kubernetes.io/proxy-http-version: "1.1"
spec:
  tls:
    - hosts:
        - api.nexusai.io
        - stream.nexusai.io
      secretName: nexusai-tls
  rules:
    - host: api.nexusai.io
      http:
        paths:
          - path: /
            pathType: Prefix
            backend:
              service:
                name: nexusai-api-svc
                port:
                  number: 80
    - host: stream.nexusai.io
      http:
        paths:
          - path: /
            pathType: Prefix
            backend:
              service:
                name: nexusai-stream-svc
                port:
                  number: 80
```

---

## 4. CI/CD Pipelines

### CI — Build & Test

```yaml
# .github/workflows/ci.yml
name: CI

on:
  push:
    branches: [main, develop]
  pull_request:
    branches: [main]

env:
  DOTNET_VERSION: '9.0.x'
  GO_VERSION: '1.23'

jobs:
  dotnet-build-test:
    name: .NET Build & Test
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4

      - name: Setup .NET
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: ${{ env.DOTNET_VERSION }}

      - name: Restore dependencies
        run: dotnet restore NexusAI.sln

      - name: Build
        run: dotnet build NexusAI.sln --no-restore -c Release

      - name: Unit Tests
        run: |
          dotnet test tests/unit/ \
            --no-build \
            --collect:"XPlat Code Coverage" \
            --results-directory ./test-results \
            --logger "trx;LogFileName=unit-tests.trx"

      - name: Architecture Tests
        run: |
          dotnet test tests/architecture/ \
            --no-build \
            --logger "trx;LogFileName=arch-tests.trx"

      - name: Integration Tests
        run: |
          dotnet test tests/integration/ \
            --no-build \
            --logger "trx;LogFileName=integration-tests.trx"

      - name: Upload test results
        uses: actions/upload-artifact@v4
        if: always()
        with:
          name: test-results
          path: ./test-results

      - name: Upload coverage to Codecov
        uses: codecov/codecov-action@v4
        with:
          token: ${{ secrets.CODECOV_TOKEN }}
          files: '**/coverage.cobertura.xml'

  go-build-test:
    name: Go Build & Test
    runs-on: ubuntu-latest
    defaults:
      run:
        working-directory: services/nexus-stream
    steps:
      - uses: actions/checkout@v4

      - name: Setup Go
        uses: actions/setup-go@v5
        with:
          go-version: ${{ env.GO_VERSION }}
          cache-dependency-path: services/nexus-stream/go.sum

      - name: Vet
        run: go vet ./...

      - name: Test with race detector
        run: go test -race -coverprofile=coverage.out ./...

      - name: Benchmark
        run: go test -bench=. -benchmem ./... | tee benchmark-results.txt

  security-scan:
    name: Security Scanning
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4

      - name: Run Trivy vulnerability scan
        uses: aquasecurity/trivy-action@master
        with:
          scan-type: 'fs'
          scan-ref: '.'
          format: 'sarif'
          output: 'trivy-results.sarif'

      - name: Upload SARIF
        uses: github/codeql-action/upload-sarif@v3
        with:
          sarif_file: 'trivy-results.sarif'

      - name: .NET Security Audit
        run: dotnet list package --vulnerable --include-transitive

  docker-build:
    name: Docker Build
    runs-on: ubuntu-latest
    needs: [dotnet-build-test, go-build-test]
    steps:
      - uses: actions/checkout@v4

      - name: Set up Docker Buildx
        uses: docker/setup-buildx-action@v3

      - name: Build API image (no push)
        uses: docker/build-push-action@v6
        with:
          context: .
          file: infra/docker/Dockerfile.api
          push: false
          tags: nexusai/api:${{ github.sha }}
          cache-from: type=gha
          cache-to: type=gha,mode=max

      - name: Build Stream image (no push)
        uses: docker/build-push-action@v6
        with:
          context: .
          file: infra/docker/Dockerfile.stream
          push: false
          tags: nexusai/stream:${{ github.sha }}
          cache-from: type=gha
          cache-to: type=gha,mode=max
```

### CD — Deploy to Staging

```yaml
# .github/workflows/cd-staging.yml
name: CD — Staging

on:
  push:
    branches: [main]

jobs:
  deploy-staging:
    name: Deploy to Staging
    runs-on: ubuntu-latest
    environment:
      name: staging
      url: https://staging.nexusai.io
    steps:
      - uses: actions/checkout@v4

      - name: Login to registry
        uses: docker/login-action@v3
        with:
          registry: ghcr.io
          username: ${{ github.actor }}
          password: ${{ secrets.GITHUB_TOKEN }}

      - name: Build & Push API
        uses: docker/build-push-action@v6
        with:
          context: .
          file: infra/docker/Dockerfile.api
          push: true
          tags: |
            ghcr.io/${{ github.repository }}/api:latest
            ghcr.io/${{ github.repository }}/api:${{ github.sha }}

      - name: Build & Push Stream
        uses: docker/build-push-action@v6
        with:
          context: .
          file: infra/docker/Dockerfile.stream
          push: true
          tags: |
            ghcr.io/${{ github.repository }}/stream:latest
            ghcr.io/${{ github.repository }}/stream:${{ github.sha }}

      - name: Set kubectl context
        uses: azure/k8s-set-context@v4
        with:
          kubeconfig: ${{ secrets.KUBE_CONFIG_STAGING }}

      - name: Deploy to Kubernetes
        run: |
          # Update image tags
          kubectl set image deployment/nexusai-api \
            api=ghcr.io/${{ github.repository }}/api:${{ github.sha }} \
            -n nexusai-staging

          kubectl set image deployment/nexusai-stream \
            stream=ghcr.io/${{ github.repository }}/stream:${{ github.sha }} \
            -n nexusai-staging

          # Wait for rollout
          kubectl rollout status deployment/nexusai-api -n nexusai-staging --timeout=5m
          kubectl rollout status deployment/nexusai-stream -n nexusai-staging --timeout=5m

      - name: Run smoke tests
        run: |
          curl -f https://staging-api.nexusai.io/health/ready
          curl -f https://staging-stream.nexusai.io/health/ready
```

---

## 5. Environment Strategy

### Environment Matrix

| Environment | Branch | Purpose | AI Provider |
|-------------|--------|---------|-------------|
| `local` | any | Developer local setup | Ollama (free) |
| `dev` | `feature/*` | Dev integration | OpenAI (mocked) |
| `staging` | `main` | Pre-prod testing | OpenAI (real, limited) |
| `production` | `release/*` | Live traffic | OpenAI / Azure OpenAI |

### Environment Variables Reference

```bash
# .env.example

# ── Application ──────────────────────────────────────────────
ASPNETCORE_ENVIRONMENT=Development
API_BASE_URL=http://localhost:5000
NEXUSSTREAM_BASE_URL=http://localhost:5001

# ── Database ─────────────────────────────────────────────────
MONGODB_CONNECTION_STRING=mongodb://root:rootpassword@localhost:27017/nexusai?authSource=admin
MONGODB_DATABASE_NAME=nexusai

# ── Cache ────────────────────────────────────────────────────
REDIS_CONNECTION_STRING=localhost:6379,password=redispassword
REDIS_SEMANTIC_CACHE_TTL_SECONDS=3600

# ── Auth ─────────────────────────────────────────────────────
JWT_SECRET_KEY=your-256-bit-secret-key-here
JWT_ISSUER=https://nexusai.io
JWT_AUDIENCE=nexusai-api
JWT_EXPIRY_MINUTES=60
JWT_REFRESH_EXPIRY_DAYS=30

# ── AI Providers ─────────────────────────────────────────────
OPENAI_API_KEY=sk-...
OPENAI_DEFAULT_MODEL=gpt-4o-mini
OPENAI_EMBEDDING_MODEL=text-embedding-3-small

AZURE_OPENAI_ENDPOINT=https://your-resource.openai.azure.com
AZURE_OPENAI_KEY=...
AZURE_OPENAI_DEPLOYMENT_ID=gpt-4o

OLLAMA_BASE_URL=http://localhost:11434

# Default provider: openai | azure-openai | ollama
DEFAULT_LLM_PROVIDER=openai

# ── File Storage ─────────────────────────────────────────────
STORAGE_TYPE=local              # local | azure-blob | s3
STORAGE_LOCAL_PATH=./uploads
AZURE_STORAGE_CONNECTION_STRING=DefaultEndpointsProtocol=https;...
AWS_S3_BUCKET=nexusai-documents
AWS_REGION=us-east-1

# ── Observability ─────────────────────────────────────────────
OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317
OTEL_SERVICE_NAME=nexusai-api
OTEL_SERVICE_VERSION=1.0.0
SEQ_URL=http://localhost:5341

# ── Go Stream Service ─────────────────────────────────────────
REDIS_URL=localhost:6379
REDIS_PASSWORD=redispassword
STREAM_PORT=8081
WORKER_POOL_SIZE=50
JOB_QUEUE_BUFFER=1000
```
