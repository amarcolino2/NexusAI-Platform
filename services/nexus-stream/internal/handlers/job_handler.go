package handlers

import (
	"encoding/json"
	"net/http"
	"strings"

	"github.com/nexusai/nexus-stream/internal/config"
	"github.com/nexusai/nexus-stream/internal/jobs"
)

type JobHandler struct {
	cfg  *config.Config
	pool *jobs.WorkerPool
}

func NewJobHandler(cfg *config.Config, pool *jobs.WorkerPool) *JobHandler {
	return &JobHandler{cfg: cfg, pool: pool}
}

type SubmitJobRequest struct {
	Type    string         `json:"type"`
	Payload map[string]any `json:"payload"`
}

type JobResponse struct {
	JobID  string `json:"job_id"`
	Status string `json:"status"`
}

func (h *JobHandler) ServeHTTP(w http.ResponseWriter, r *http.Request) {
	path := strings.TrimPrefix(r.URL.Path, "/jobs/")

	switch {
	case r.Method == http.MethodPost && path == "":
		h.submitJob(w, r)
	case r.Method == http.MethodGet && path != "":
		h.getJobStatus(w, r, path)
	default:
		http.Error(w, "not found", http.StatusNotFound)
	}
}

func (h *JobHandler) submitJob(w http.ResponseWriter, r *http.Request) {
	var req SubmitJobRequest
	if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
		http.Error(w, `{"error":"invalid_body"}`, http.StatusBadRequest)
		return
	}

	jobID, err := h.pool.Submit(r.Context(), req.Type, req.Payload)
	if err != nil {
		http.Error(w, `{"error":"submission_failed"}`, http.StatusInternalServerError)
		return
	}

	w.Header().Set("Content-Type", "application/json")
	w.WriteHeader(http.StatusAccepted)
	_ = json.NewEncoder(w).Encode(JobResponse{JobID: jobID, Status: "queued"})
}

func (h *JobHandler) getJobStatus(w http.ResponseWriter, r *http.Request, jobID string) {
	status, err := h.pool.GetStatus(r.Context(), jobID)
	if err != nil {
		http.Error(w, `{"error":"not_found"}`, http.StatusNotFound)
		return
	}

	w.Header().Set("Content-Type", "application/json")
	_ = json.NewEncoder(w).Encode(map[string]string{"job_id": jobID, "status": status})
}
