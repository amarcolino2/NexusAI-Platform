package server

import (
	"context"
	"net/http"
	"time"

	"github.com/nexusai/nexus-stream/internal/config"
	"github.com/nexusai/nexus-stream/internal/handlers"
	"github.com/nexusai/nexus-stream/internal/jobs"
)

type Server struct {
	cfg        *config.Config
	httpServer *http.Server
	workerPool *jobs.WorkerPool
}

func New(cfg *config.Config) *Server {
	pool := jobs.NewWorkerPool(cfg.WorkerCount, cfg.RedisURL)

	mux := http.NewServeMux()
	mux.Handle("/health", http.HandlerFunc(healthHandler))
	mux.Handle("/stream/", applyMiddleware(
		http.HandlerFunc(handlers.NewStreamHandler(cfg).ServeHTTP),
		RequestID,
		Logger,
		Auth(cfg.JWTSecret),
	))
	mux.Handle("/jobs/", applyMiddleware(
		http.HandlerFunc(handlers.NewJobHandler(cfg, pool).ServeHTTP),
		RequestID,
		Logger,
		Auth(cfg.JWTSecret),
	))

	return &Server{
		cfg:        cfg,
		workerPool: pool,
		httpServer: &http.Server{
			Addr:         ":" + cfg.Port,
			Handler:      mux,
			ReadTimeout:  30 * time.Second,
			WriteTimeout: 5 * time.Minute, // Long for SSE streams
			IdleTimeout:  120 * time.Second,
		},
	}
}

func (s *Server) Start(ctx context.Context) error {
	go s.workerPool.Start(ctx)

	go func() {
		<-ctx.Done()
		shutdownCtx, cancel := context.WithTimeout(context.Background(), 30*time.Second)
		defer cancel()
		_ = s.httpServer.Shutdown(shutdownCtx)
	}()

	return s.httpServer.ListenAndServe()
}

func healthHandler(w http.ResponseWriter, r *http.Request) {
	w.Header().Set("Content-Type", "application/json")
	w.WriteHeader(http.StatusOK)
	_, _ = w.Write([]byte(`{"status":"ok","service":"nexus-stream"}`))
}

func applyMiddleware(h http.Handler, middlewares ...func(http.Handler) http.Handler) http.Handler {
	for i := len(middlewares) - 1; i >= 0; i-- {
		h = middlewares[i](h)
	}
	return h
}
