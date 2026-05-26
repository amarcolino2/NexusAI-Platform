package handlers

import (
	"context"
	"net/http"
	"strings"
	"time"

	"github.com/nexusai/nexus-stream/internal/config"
	"github.com/nexusai/nexus-stream/internal/streaming"
)

type StreamHandler struct {
	cfg *config.Config
}

func NewStreamHandler(cfg *config.Config) *StreamHandler {
	return &StreamHandler{cfg: cfg}
}

func (h *StreamHandler) ServeHTTP(w http.ResponseWriter, r *http.Request) {
	if r.Method != http.MethodGet {
		http.Error(w, "method not allowed", http.StatusMethodNotAllowed)
		return
	}

	// Extract job ID from path: /stream/{jobId}
	jobID := strings.TrimPrefix(r.URL.Path, "/stream/")
	if jobID == "" {
		http.Error(w, `{"error":"job_id required"}`, http.StatusBadRequest)
		return
	}

	writer := streaming.NewSSEWriter(w)

	ctx, cancel := context.WithTimeout(r.Context(), h.cfg.StreamTimeout)
	defer cancel()

	// Keepalive ticker
	ticker := time.NewTicker(15 * time.Second)
	defer ticker.Stop()

	// In production: subscribe to Redis Stream for this jobID
	// and forward token events to the SSE writer.
	// For scaffold: simulate a short stream.
	tokens := []string{"Hello", " from", " NexusAI", " streaming!"}
	for _, token := range tokens {
		select {
		case <-ctx.Done():
			_ = writer.WriteError("stream_timeout", "Request timed out")
			return
		case <-ticker.C:
			if err := writer.WriteKeepalive(); err != nil {
				return
			}
		default:
			if err := writer.WriteToken(token); err != nil {
				return
			}
			time.Sleep(50 * time.Millisecond)
		}
	}

	_ = writer.WriteDone(jobID)
}
