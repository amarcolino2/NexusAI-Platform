package jobs

import (
	"context"
	"encoding/json"
	"fmt"
	"time"

	"github.com/google/uuid"
	"github.com/redis/go-redis/v9"
)

const (
	streamKey     = "nexusai:jobs:stream"
	statusKeyFmt  = "nexusai:jobs:status:%s"
)

type WorkerPool struct {
	workerCount int
	redisClient *redis.Client
}

func NewWorkerPool(workerCount int, redisURL string) *WorkerPool {
	opts, _ := redis.ParseURL(redisURL)
	return &WorkerPool{
		workerCount: workerCount,
		redisClient: redis.NewClient(opts),
	}
}

func (p *WorkerPool) Start(ctx context.Context) {
	for i := 0; i < p.workerCount; i++ {
		go p.worker(ctx, i)
	}
}

func (p *WorkerPool) Submit(ctx context.Context, jobType string, payload map[string]any) (string, error) {
	jobID := uuid.New().String()

	data, err := json.Marshal(map[string]any{
		"job_id":  jobID,
		"type":    jobType,
		"payload": payload,
	})
	if err != nil {
		return "", err
	}

	if err := p.redisClient.XAdd(ctx, &redis.XAddArgs{
		Stream: streamKey,
		Values: map[string]any{"data": string(data)},
	}).Err(); err != nil {
		return "", err
	}

	statusKey := fmt.Sprintf(statusKeyFmt, jobID)
	_ = p.redisClient.Set(ctx, statusKey, "queued", 24*time.Hour)

	return jobID, nil
}

func (p *WorkerPool) GetStatus(ctx context.Context, jobID string) (string, error) {
	statusKey := fmt.Sprintf(statusKeyFmt, jobID)
	status, err := p.redisClient.Get(ctx, statusKey).Result()
	if err == redis.Nil {
		return "", fmt.Errorf("job not found: %s", jobID)
	}
	return status, err
}

func (p *WorkerPool) worker(ctx context.Context, id int) {
	groupName := "nexus-stream-workers"
	consumerName := fmt.Sprintf("worker-%d", id)

	// Create consumer group if not exists (ignore BUSYGROUP error)
	_ = p.redisClient.XGroupCreateMkStream(ctx, streamKey, groupName, "0")

	for {
		select {
		case <-ctx.Done():
			return
		default:
		}

		msgs, err := p.redisClient.XReadGroup(ctx, &redis.XReadGroupArgs{
			Group:    groupName,
			Consumer: consumerName,
			Streams:  []string{streamKey, ">"},
			Count:    1,
			Block:    5 * time.Second,
		}).Result()

		if err != nil || len(msgs) == 0 {
			continue
		}

		for _, msg := range msgs[0].Messages {
			p.processMessage(ctx, msg)
			_ = p.redisClient.XAck(ctx, streamKey, groupName, msg.ID)
		}
	}
}

func (p *WorkerPool) processMessage(ctx context.Context, msg redis.XMessage) {
	dataStr, ok := msg.Values["data"].(string)
	if !ok {
		return
	}

	var job map[string]any
	if err := json.Unmarshal([]byte(dataStr), &job); err != nil {
		return
	}

	jobID, _ := job["job_id"].(string)
	statusKey := fmt.Sprintf(statusKeyFmt, jobID)

	_ = p.redisClient.Set(ctx, statusKey, "processing", 24*time.Hour)
	// Actual job processing logic goes here
	time.Sleep(100 * time.Millisecond) // Simulate work
	_ = p.redisClient.Set(ctx, statusKey, "completed", 24*time.Hour)
}
