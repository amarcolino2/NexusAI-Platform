# Go Service Design — NexusStream

## Table of Contents

1. [Service Overview](#1-service-overview)
2. [Responsibilities](#2-responsibilities)
3. [API Specification](#3-api-specification)
4. [Concurrency Model](#4-concurrency-model)
5. [Streaming Architecture](#5-streaming-architecture)
6. [Worker Architecture](#6-worker-architecture)
7. [Semantic Cache Operations](#7-semantic-cache-operations)
8. [Error Handling and Resilience](#8-error-handling-and-resilience)
9. [Configuration and Observability](#9-configuration-and-observability)
10. [Project Structure](#10-project-structure)

---

## 1. Service Overview

**NexusStream** is the high-performance AI processing service built in Go. It handles all latency-sensitive and throughput-intensive AI operations that would strain a synchronous .NET API.

### Why Go?

| Concern | .NET (Async/Await) | Go (Goroutines) |
|---------|-------------------|-----------------|
| Token streaming | Good (IAsyncEnumerable) | Excellent (native channels) |
| Thousands of concurrent connections | Good (Kestrel) | Excellent (epoll/kqueue, tiny goroutine stacks) |
| Worker pool management | Adequate (BackgroundService) | Natural (goroutine workers) |
| Memory overhead per connection | ~4KB (ASP.NET) | ~2KB (goroutine) |
| Cold start time | ~1-2s | < 100ms |
| Binary size | Large | Small (~10MB) |

NexusStream owns **all streaming I/O** and **background AI job processing**. The .NET API orchestrates business logic; NexusStream executes the compute-intensive AI pipeline execution.

---

## 2. Responsibilities

### Primary Responsibilities

1. **Token Streaming** — Stream LLM responses token-by-token to clients via SSE
2. **Async AI Pipeline Execution** — Process background AI jobs from Redis Streams
3. **Semantic Cache Reads** — High-speed semantic similarity lookup via Redis
4. **Connection Management** — Maintain thousands of concurrent SSE connections efficiently
5. **Provider Fan-out** — Simultaneously call multiple providers for comparison/AB testing

### What NexusStream Does NOT Own

- Business logic (owned by .NET modules)
- Authentication/authorization (handled by .NET API, token passed to NexusStream)
- MongoDB write operations for domain entities (only reads vectors, writes job results)
- Prompt template management (resolved by .NET, final prompt passed to NexusStream)

---

## 3. API Specification

### HTTP Endpoints

#### `POST /v1/stream/completion`
Stream a completion from an LLM provider.

**Request:**
```json
{
  "job_id": "uuid-v4",
  "conversation_id": "uuid-v4",
  "workspace_id": "uuid-v4",
  "messages": [
    {"role": "system", "content": "You are a helpful assistant..."},
    {"role": "user", "content": "What is the refund policy?"}
  ],
  "provider": "openai",
  "model": "gpt-4o-mini",
  "temperature": 0.7,
  "max_tokens": 2048,
  "stream": true
}
```

**Response** (SSE stream):
```
data: {"type":"token","delta":"According","job_id":"...","done":false}
data: {"type":"token","delta":" to","job_id":"...","done":false}
data: {"type":"token","delta":" our","job_id":"...","done":false}
...
data: {"type":"done","content":"According to our...[full response]","usage":{"prompt_tokens":234,"completion_tokens":87,"total_tokens":321},"latency_ms":1243,"job_id":"...","done":true}
```

---

#### `POST /v1/stream/rag`
Execute a full RAG pipeline with streaming response.

**Request:**
```json
{
  "job_id": "uuid-v4",
  "conversation_id": "uuid-v4",
  "workspace_id": "uuid-v4",
  "knowledge_base_id": "uuid-v4",
  "query": "What is our refund policy?",
  "retrieval_result": {
    "hits": [
      {
        "chunk_id": "uuid-v4",
        "document_name": "hr-policy-2024.pdf",
        "content": "The refund policy allows...",
        "score": 0.923
      }
    ]
  },
  "assembled_prompt": {
    "system_content": "You are a helpful assistant...",
    "user_content": "CONTEXT:\n[Source 1: hr-policy-2024.pdf]\n...QUESTION: What is our refund policy?"
  },
  "model_config": {
    "provider": "openai",
    "model": "gpt-4o-mini",
    "temperature": 0.3,
    "max_tokens": 1024
  }
}
```

---

#### `POST /v1/jobs/dispatch`
Dispatch an async AI job to be processed by a worker.

**Request:**
```json
{
  "job_type": "embedding_generation",
  "payload": { ... },
  "priority": "normal",
  "workspace_id": "uuid-v4"
}
```

**Response:**
```json
{
  "job_id": "uuid-v4",
  "status": "queued",
  "estimated_wait_ms": 150
}
```

---

#### `GET /v1/jobs/{job_id}/status`
Poll job status for async operations.

**Response:**
```json
{
  "job_id": "uuid-v4",
  "status": "completed",
  "result": { ... },
  "started_at": "2026-05-25T10:00:00Z",
  "completed_at": "2026-05-25T10:00:03Z",
  "duration_ms": 3420
}
```

---

#### `GET /health`
Health check endpoint for Kubernetes probes.

```json
{
  "status": "healthy",
  "version": "1.0.0",
  "providers": {
    "openai": "healthy",
    "ollama": "healthy"
  },
  "redis": "healthy",
  "workers": {
    "active": 3,
    "queue_depth": 12
  }
}
```

---

## 4. Concurrency Model

```go
// NexusStream uses goroutines for all concurrent operations
// Each SSE connection = 1 goroutine (2KB stack, expandable)
// Worker pools = configurable goroutine pools with channel-based dispatch

package main

import (
    "context"
    "sync"
)

// StreamServer manages all active streaming connections
type StreamServer struct {
    mu          sync.RWMutex
    connections map[string]*StreamConnection // jobId → connection
    workerPool  *WorkerPool
    providers   ProviderRegistry
    cache       SemanticCache
}

// StreamConnection represents a single SSE stream to a client
type StreamConnection struct {
    JobID          string
    WorkspaceID    string
    ConversationID string
    TokenChan      chan StreamToken  // buffered channel for tokens
    DoneChan       chan struct{}     // close signal
    Context        context.Context
    Cancel         context.CancelFunc
}

// StreamToken represents a single streamed token or event
type StreamToken struct {
    Type    string // "token" | "done" | "error"
    Delta   string
    Done    bool
    Error   *StreamError
    Usage   *TokenUsage
}
```

### Goroutine Architecture

```
HTTP Request (POST /v1/stream/completion)
    │
    ▼
Handler Goroutine (1 per request)
    │
    ├── Creates StreamConnection with buffered TokenChan
    │
    ├── Launches Provider Goroutine
    │   └── Calls LLM Provider (blocks on HTTP streaming)
    │       └── Writes tokens to TokenChan
    │
    └── SSE Writer Goroutine
        └── Reads from TokenChan
            └── Writes SSE events to HTTP response
```

```go
func (s *StreamServer) HandleStreamCompletion(w http.ResponseWriter, r *http.Request) {
    req := parseRequest(r)
    
    // Set SSE headers
    w.Header().Set("Content-Type", "text/event-stream")
    w.Header().Set("Cache-Control", "no-cache")
    w.Header().Set("Connection", "keep-alive")
    w.Header().Set("X-Accel-Buffering", "no")
    
    ctx, cancel := context.WithTimeout(r.Context(), 120*time.Second)
    defer cancel()
    
    tokenChan := make(chan StreamToken, 100) // buffered: don't block provider
    
    // Goroutine 1: Call LLM provider, stream tokens into channel
    go func() {
        defer close(tokenChan)
        if err := s.streamFromProvider(ctx, req, tokenChan); err != nil {
            tokenChan <- StreamToken{Type: "error", Error: &StreamError{Message: err.Error()}}
        }
    }()
    
    // Main goroutine: Read from channel, write SSE events
    flusher, _ := w.(http.Flusher)
    for token := range tokenChan {
        data, _ := json.Marshal(token)
        fmt.Fprintf(w, "data: %s\n\n", data)
        flusher.Flush()
        
        if token.Done || token.Error != nil {
            break
        }
    }
}
```

---

## 5. Streaming Architecture

### SSE (Server-Sent Events) Implementation

```go
type SSEWriter struct {
    writer  http.ResponseWriter
    flusher http.Flusher
    mu      sync.Mutex
}

func NewSSEWriter(w http.ResponseWriter) (*SSEWriter, error) {
    flusher, ok := w.(http.Flusher)
    if !ok {
        return nil, errors.New("response writer does not support flushing")
    }
    
    w.Header().Set("Content-Type", "text/event-stream")
    w.Header().Set("Cache-Control", "no-cache")
    w.Header().Set("Connection", "keep-alive")
    w.Header().Set("X-Accel-Buffering", "no") // disable nginx buffering
    
    return &SSEWriter{writer: w, flusher: flusher}, nil
}

func (s *SSEWriter) SendToken(token StreamToken) error {
    s.mu.Lock()
    defer s.mu.Unlock()
    
    data, err := json.Marshal(token)
    if err != nil {
        return err
    }
    
    if _, err := fmt.Fprintf(s.writer, "data: %s\n\n", data); err != nil {
        return err
    }
    
    s.flusher.Flush()
    return nil
}

func (s *SSEWriter) SendError(err error) {
    _ = s.SendToken(StreamToken{
        Type:  "error",
        Error: &StreamError{Message: err.Error()},
        Done:  true,
    })
}
```

### OpenAI Streaming Client

```go
type OpenAIProvider struct {
    client     *http.Client
    apiKey     string
    baseURL    string
    tracer     trace.Tracer
    metrics    *ProviderMetrics
}

func (p *OpenAIProvider) StreamCompletion(
    ctx context.Context, 
    req LlmRequest, 
    tokenChan chan<- StreamToken,
) error {
    ctx, span := p.tracer.Start(ctx, "openai.stream_completion",
        trace.WithAttributes(
            attribute.String("model", req.Model),
            attribute.Int("max_tokens", req.MaxTokens),
        ))
    defer span.End()

    body, _ := json.Marshal(map[string]interface{}{
        "model":       req.Model,
        "messages":    req.Messages,
        "temperature": req.Temperature,
        "max_tokens":  req.MaxTokens,
        "stream":      true,
    })

    httpReq, _ := http.NewRequestWithContext(ctx, "POST",
        p.baseURL+"/chat/completions",
        bytes.NewReader(body))
    httpReq.Header.Set("Authorization", "Bearer "+p.apiKey)
    httpReq.Header.Set("Content-Type", "application/json")

    start := time.Now()
    resp, err := p.client.Do(httpReq)
    if err != nil {
        span.RecordError(err)
        return fmt.Errorf("openai request failed: %w", err)
    }
    defer resp.Body.Close()

    if resp.StatusCode != http.StatusOK {
        return p.handleErrorResponse(resp)
    }

    var firstToken = true
    scanner := bufio.NewScanner(resp.Body)
    
    for scanner.Scan() {
        line := scanner.Text()
        if !strings.HasPrefix(line, "data: ") {
            continue
        }
        
        data := strings.TrimPrefix(line, "data: ")
        if data == "[DONE]" {
            break
        }

        var chunk OpenAIStreamChunk
        if err := json.Unmarshal([]byte(data), &chunk); err != nil {
            continue
        }

        delta := chunk.Choices[0].Delta.Content
        if delta == "" {
            continue
        }

        if firstToken {
            p.metrics.RecordTimeToFirstToken(time.Since(start))
            firstToken = false
        }

        select {
        case tokenChan <- StreamToken{Type: "token", Delta: delta}:
        case <-ctx.Done():
            return ctx.Err()
        }
    }

    usage := chunk.Usage // last chunk has usage
    tokenChan <- StreamToken{
        Type:  "done",
        Done:  true,
        Usage: &TokenUsage{
            PromptTokens:     usage.PromptTokens,
            CompletionTokens: usage.CompletionTokens,
            TotalTokens:      usage.TotalTokens,
        },
        LatencyMs: int64(time.Since(start).Milliseconds()),
    }

    p.metrics.RecordCompletion(req.Model, usage.TotalTokens, time.Since(start))
    return nil
}
```

---

## 6. Worker Architecture

### Worker Pool

```go
type WorkerPool struct {
    workers    int
    jobChan    chan Job
    resultChan chan JobResult
    wg         sync.WaitGroup
    metrics    *WorkerMetrics
}

func NewWorkerPool(workers int) *WorkerPool {
    pool := &WorkerPool{
        workers: workers,
        jobChan: make(chan Job, workers*10), // buffered job queue
    }
    pool.Start()
    return pool
}

func (p *WorkerPool) Start() {
    for i := 0; i < p.workers; i++ {
        p.wg.Add(1)
        go p.worker(i)
    }
}

func (p *WorkerPool) worker(id int) {
    defer p.wg.Done()
    
    for job := range p.jobChan {
        start := time.Now()
        
        result, err := job.Execute(job.Context)
        
        p.metrics.RecordJobDuration(job.Type, time.Since(start), err == nil)
        
        if err != nil {
            slog.Error("job failed",
                "worker_id", id,
                "job_id", job.ID,
                "job_type", job.Type,
                "error", err)
        }
        
        p.resultChan <- JobResult{Job: job, Result: result, Error: err}
    }
}
```

### Redis Stream Consumer

```go
type RedisStreamWorker struct {
    client      *redis.Client
    streamKey   string
    groupName   string
    consumerID  string
    pool        *WorkerPool
    handlers    map[string]JobHandler
}

func (w *RedisStreamWorker) Start(ctx context.Context) error {
    // Create consumer group (idempotent)
    _ = w.client.XGroupCreateMkStream(ctx, w.streamKey, w.groupName, "0").Err()

    for {
        // Read up to 10 messages, block up to 5 seconds
        results, err := w.client.XReadGroup(ctx, &redis.XReadGroupArgs{
            Group:    w.groupName,
            Consumer: w.consumerID,
            Streams:  []string{w.streamKey, ">"},
            Count:    10,
            Block:    5 * time.Second,
        }).Result()

        if err == redis.Nil {
            continue // no messages, try again
        }
        if err != nil {
            if ctx.Err() != nil {
                return nil // context cancelled, normal shutdown
            }
            slog.Error("redis stream read error", "error", err)
            time.Sleep(time.Second) // backoff
            continue
        }

        for _, stream := range results {
            for _, msg := range stream.Messages {
                go w.processMessage(ctx, msg) // process concurrently
            }
        }
    }
}

func (w *RedisStreamWorker) processMessage(ctx context.Context, msg redis.XMessage) {
    jobType := msg.Values["type"].(string)
    handler, ok := w.handlers[jobType]
    if !ok {
        slog.Warn("no handler for job type", "type", jobType)
        w.ack(ctx, msg.ID) // ack to prevent redelivery
        return
    }

    if err := handler.Handle(ctx, msg.Values); err != nil {
        slog.Error("job handler failed", "job_id", msg.ID, "error", err)
        // Don't ack — will be redelivered after visibility timeout
        return
    }

    w.ack(ctx, msg.ID)
}

func (w *RedisStreamWorker) ack(ctx context.Context, msgID string) {
    if err := w.client.XAck(ctx, w.streamKey, w.groupName, msgID).Err(); err != nil {
        slog.Error("failed to ack message", "msg_id", msgID, "error", err)
    }
}
```

---

## 7. Semantic Cache Operations

```go
type SemanticCache struct {
    redis     *redis.Client
    threshold float32
    ttl       time.Duration
}

// Fast cosine similarity lookup using pre-computed embeddings in Redis
func (c *SemanticCache) Lookup(
    ctx context.Context,
    queryEmbedding []float32,
    knowledgeBaseID string,
) (*CachedResponse, error) {
    
    // Get all cache entry keys for this KB
    indexKey := fmt.Sprintf("nexusai:semantic-cache:index:%s", knowledgeBaseID)
    entries, err := c.redis.ZRangeWithScores(ctx, indexKey, 0, -1).Result()
    if err != nil {
        return nil, err
    }

    var bestKey string
    var bestScore float32 = -1

    for _, entry := range entries {
        cacheKey := entry.Member.(string)
        
        // Get stored embedding
        embeddingBytes, err := c.redis.HGet(ctx, cacheKey, "embedding").Bytes()
        if err != nil {
            continue
        }
        
        storedEmbedding := deserializeEmbedding(embeddingBytes)
        similarity := cosineSimilarity(queryEmbedding, storedEmbedding)
        
        if similarity > bestScore {
            bestScore = similarity
            bestKey = cacheKey
        }
    }

    if bestScore < c.threshold || bestKey == "" {
        return nil, nil // cache miss
    }

    // Retrieve cached response
    data, err := c.redis.HGetAll(ctx, bestKey).Result()
    if err != nil {
        return nil, err
    }

    return &CachedResponse{
        Content:         data["content"],
        Citations:       deserializeCitations(data["citations"]),
        SimilarityScore: bestScore,
        CachedAt:        parseTime(data["cached_at"]),
    }, nil
}

func cosineSimilarity(a, b []float32) float32 {
    var dotProduct, normA, normB float32
    for i := range a {
        dotProduct += a[i] * b[i]
        normA += a[i] * a[i]
        normB += b[i] * b[i]
    }
    if normA == 0 || normB == 0 {
        return 0
    }
    return dotProduct / (float32(math.Sqrt(float64(normA))) * float32(math.Sqrt(float64(normB))))
}
```

---

## 8. Error Handling and Resilience

### Circuit Breaker

```go
type CircuitBreaker struct {
    mu           sync.Mutex
    state        CircuitState
    failureCount int
    threshold    int
    resetTimeout time.Duration
    lastFailure  time.Time
}

type CircuitState int
const (
    StateClosed   CircuitState = iota // Normal operation
    StateOpen                         // Rejecting requests
    StateHalfOpen                     // Testing recovery
)

func (cb *CircuitBreaker) Execute(ctx context.Context, fn func() error) error {
    cb.mu.Lock()
    
    switch cb.state {
    case StateOpen:
        if time.Since(cb.lastFailure) > cb.resetTimeout {
            cb.state = StateHalfOpen
        } else {
            cb.mu.Unlock()
            return ErrCircuitOpen
        }
    }
    cb.mu.Unlock()
    
    err := fn()
    
    cb.mu.Lock()
    defer cb.mu.Unlock()
    
    if err != nil {
        cb.failureCount++
        cb.lastFailure = time.Now()
        if cb.failureCount >= cb.threshold {
            cb.state = StateOpen
        }
    } else {
        cb.failureCount = 0
        cb.state = StateClosed
    }
    
    return err
}
```

### Retry with Exponential Backoff

```go
func WithRetry(ctx context.Context, maxAttempts int, fn func() error) error {
    var lastErr error
    for attempt := 0; attempt < maxAttempts; attempt++ {
        if err := fn(); err != nil {
            lastErr = err
            if !isRetryable(err) {
                return err
            }
            
            backoff := time.Duration(math.Pow(2, float64(attempt))) * 100 * time.Millisecond
            jitter := time.Duration(rand.Intn(100)) * time.Millisecond
            
            select {
            case <-time.After(backoff + jitter):
            case <-ctx.Done():
                return ctx.Err()
            }
            continue
        }
        return nil
    }
    return fmt.Errorf("max retries exceeded: %w", lastErr)
}

func isRetryable(err error) bool {
    var rateLimitErr *RateLimitError
    var serverErr *ServerError
    return errors.As(err, &rateLimitErr) || 
           (errors.As(err, &serverErr) && serverErr.StatusCode >= 500)
}
```

---

## 9. Configuration and Observability

### OpenTelemetry Integration

```go
func initTelemetry(cfg Config) (func(), error) {
    ctx := context.Background()

    // Traces
    traceExporter, err := otlptracegrpc.New(ctx,
        otlptracegrpc.WithEndpoint(cfg.OTLPEndpoint),
        otlptracegrpc.WithInsecure(),
    )
    
    tp := trace.NewTracerProvider(
        trace.WithBatcher(traceExporter),
        trace.WithResource(resource.NewWithAttributes(
            semconv.SchemaURL,
            semconv.ServiceName("nexus-stream"),
            semconv.ServiceVersion(cfg.Version),
            attribute.String("deployment.environment", cfg.Environment),
        )),
    )
    otel.SetTracerProvider(tp)

    // Metrics
    metricExporter, _ := otlpmetricgrpc.New(ctx,
        otlpmetricgrpc.WithEndpoint(cfg.OTLPEndpoint),
        otlpmetricgrpc.WithInsecure(),
    )
    mp := metric.NewMeterProvider(metric.WithReader(
        metric.NewPeriodicReader(metricExporter, metric.WithInterval(15*time.Second)),
    ))
    otel.SetMeterProvider(mp)

    return func() {
        _ = tp.Shutdown(ctx)
        _ = mp.Shutdown(ctx)
    }, nil
}
```

### Structured Logging

```go
// Uses slog (Go standard library structured logging)
func setupLogger(level string) {
    var logLevel slog.Level
    _ = logLevel.UnmarshalText([]byte(level))
    
    slog.SetDefault(slog.New(slog.NewJSONHandler(os.Stdout, &slog.HandlerOptions{
        Level: logLevel,
        ReplaceAttr: func(groups []string, a slog.Attr) slog.Attr {
            // Rename "msg" to "message" for ELK compatibility
            if a.Key == slog.MessageKey {
                return slog.Attr{Key: "message", Value: a.Value}
            }
            return a
        },
    })))
}

// Usage
slog.InfoContext(ctx, "stream completed",
    "job_id", jobID,
    "provider", provider,
    "model", model,
    "total_tokens", usage.TotalTokens,
    "latency_ms", latencyMs,
    "trace_id", span.SpanContext().TraceID().String(),
)
```

---

## 10. Project Structure

```
services/nexus-stream/
├── cmd/
│   └── server/
│       └── main.go                 # Entry point, wiring
├── internal/
│   ├── api/
│   │   ├── handlers/
│   │   │   ├── stream_handler.go   # SSE streaming handlers
│   │   │   ├── job_handler.go      # Job dispatch/status handlers
│   │   │   └── health_handler.go   # Health check
│   │   ├── middleware/
│   │   │   ├── auth.go             # JWT validation middleware
│   │   │   ├── tracing.go          # OTel trace injection
│   │   │   └── logging.go          # Request logging
│   │   └── router.go               # HTTP router setup (chi)
│   ├── providers/
│   │   ├── interface.go            # ILlmProvider interface
│   │   ├── openai/
│   │   │   ├── client.go           # OpenAI API client
│   │   │   └── mapper.go           # Request/response mapping
│   │   ├── ollama/
│   │   │   ├── client.go           # Ollama API client
│   │   │   └── mapper.go
│   │   └── registry.go             # Provider registry and routing
│   ├── streaming/
│   │   ├── sse_writer.go           # SSE event writer
│   │   ├── stream_server.go        # Connection management
│   │   └── token_aggregator.go     # Aggregate complete response from tokens
│   ├── workers/
│   │   ├── pool.go                 # Worker goroutine pool
│   │   ├── redis_consumer.go       # Redis Streams consumer
│   │   └── handlers/
│   │       ├── embedding_handler.go
│   │       └── pipeline_handler.go
│   ├── cache/
│   │   ├── semantic_cache.go       # Semantic similarity cache
│   │   └── redis_cache.go          # Redis operations
│   ├── resilience/
│   │   ├── circuit_breaker.go
│   │   └── retry.go
│   └── telemetry/
│       ├── tracer.go               # OTel tracer
│       ├── metrics.go              # Custom metrics
│       └── logger.go               # Structured logger
├── pkg/
│   ├── models/                     # Shared data models
│   └── config/                     # Configuration loading
├── test/
│   ├── integration/
│   └── benchmarks/
├── go.mod
├── go.sum
├── Dockerfile
└── .air.toml                       # Live reload for development
```
