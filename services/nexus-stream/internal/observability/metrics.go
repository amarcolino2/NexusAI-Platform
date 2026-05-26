package observability

import (
	"context"

	"go.opentelemetry.io/otel"
	"go.opentelemetry.io/otel/attribute"
	"go.opentelemetry.io/otel/metric"
)

const meterName = "nexusai.stream"

// NexusStreamMetrics holds all OTel metric instruments for the NexusStream service.
// Instruments follow the NexusAI naming convention: nexusai.stream.<subsystem>.<name>.
type NexusStreamMetrics struct {
	// SSE connections currently active
	SseActiveConnections metric.Int64UpDownCounter
	// Bytes sent to SSE clients (cumulative)
	SseBytesTotal metric.Int64Counter
	// Jobs currently sitting in the Redis Streams consumer group backlog
	JobQueueDepth metric.Int64UpDownCounter
	// Total jobs successfully processed
	JobsProcessedTotal metric.Int64Counter
	// Total jobs that failed (after retries)
	JobFailuresTotal metric.Int64Counter
	// End-to-end latency from job ingestion to SSE delivery (milliseconds)
	StreamLatencyMs metric.Float64Histogram
	// Redis command latency (milliseconds) — tagged by command name
	RedisCommandLatencyMs metric.Float64Histogram
}

// NewNexusStreamMetrics creates and registers all instruments against the global MeterProvider.
// Call this once at application startup, after SetupOTel().
func NewNexusStreamMetrics() (*NexusStreamMetrics, error) {
	m := otel.Meter(meterName, metric.WithInstrumentationVersion("1.0.0"))

	sseActive, err := m.Int64UpDownCounter(
		"nexusai.stream.sse.active_connections",
		metric.WithDescription("Number of currently active SSE client connections"),
		metric.WithUnit("{connection}"),
	)
	if err != nil {
		return nil, err
	}

	sseBytes, err := m.Int64Counter(
		"nexusai.stream.sse.bytes_total",
		metric.WithDescription("Total bytes sent over SSE connections"),
		metric.WithUnit("By"),
	)
	if err != nil {
		return nil, err
	}

	queueDepth, err := m.Int64UpDownCounter(
		"nexusai.stream.job.queue_depth",
		metric.WithDescription("Current number of jobs in the Redis Streams consumer group backlog"),
		metric.WithUnit("{job}"),
	)
	if err != nil {
		return nil, err
	}

	jobsProcessed, err := m.Int64Counter(
		"nexusai.stream.jobs.processed_total",
		metric.WithDescription("Total jobs successfully processed"),
		metric.WithUnit("{job}"),
	)
	if err != nil {
		return nil, err
	}

	jobFailures, err := m.Int64Counter(
		"nexusai.stream.jobs.failures_total",
		metric.WithDescription("Total jobs that failed after all retries"),
		metric.WithUnit("{job}"),
	)
	if err != nil {
		return nil, err
	}

	streamLatency, err := m.Float64Histogram(
		"nexusai.stream.latency_ms",
		metric.WithDescription("End-to-end latency from job ingestion to SSE delivery (milliseconds)"),
		metric.WithUnit("ms"),
		metric.WithExplicitBucketBoundaries(
			10, 25, 50, 100, 250, 500, 1000, 2500, 5000, 10000,
		),
	)
	if err != nil {
		return nil, err
	}

	redisLatency, err := m.Float64Histogram(
		"nexusai.stream.redis.command_latency_ms",
		metric.WithDescription("Redis command round-trip latency (milliseconds)"),
		metric.WithUnit("ms"),
		metric.WithExplicitBucketBoundaries(0.5, 1, 2, 5, 10, 25, 50, 100),
	)
	if err != nil {
		return nil, err
	}

	return &NexusStreamMetrics{
		SseActiveConnections:  sseActive,
		SseBytesTotal:         sseBytes,
		JobQueueDepth:         queueDepth,
		JobsProcessedTotal:    jobsProcessed,
		JobFailuresTotal:      jobFailures,
		StreamLatencyMs:       streamLatency,
		RedisCommandLatencyMs: redisLatency,
	}, nil
}

// ─── Convenience helpers ─────────────────────────────────────────────────────

// IncrSSE increments the active SSE connection gauge and returns a cleanup func.
//
//	defer metrics.IncrSSE(ctx, workspaceID)()
func (nm *NexusStreamMetrics) IncrSSE(ctx context.Context, workspaceID string) func() {
	attrs := metric.WithAttributes(attribute.String("nexusai.workspace.id", workspaceID))
	nm.SseActiveConnections.Add(ctx, 1, attrs)
	return func() { nm.SseActiveConnections.Add(ctx, -1, attrs) }
}

// RecordJobProcessed records one successful job processing, optionally tagging the job type.
func (nm *NexusStreamMetrics) RecordJobProcessed(ctx context.Context, jobType string, latencyMs float64) {
	attrs := metric.WithAttributes(attribute.String("nexusai.stream.job.type", jobType))
	nm.JobsProcessedTotal.Add(ctx, 1, attrs)
	nm.StreamLatencyMs.Record(ctx, latencyMs, attrs)
}

// RecordJobFailure records a failed job.
func (nm *NexusStreamMetrics) RecordJobFailure(ctx context.Context, jobType, reason string) {
	nm.JobFailuresTotal.Add(ctx, 1,
		metric.WithAttributes(
			attribute.String("nexusai.stream.job.type",            jobType),
			attribute.String("nexusai.stream.job.failure_reason",  reason),
		))
}

// RecordRedisCommand records a Redis command latency, tagged by command name.
func (nm *NexusStreamMetrics) RecordRedisCommand(ctx context.Context, command string, latencyMs float64) {
	nm.RedisCommandLatencyMs.Record(ctx, latencyMs,
		metric.WithAttributes(attribute.String("db.operation", command)))
}
