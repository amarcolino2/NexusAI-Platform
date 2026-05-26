package main

import (
	"context"
	"fmt"
	"log/slog"
	"net/http"
	"os"
	"os/signal"
	"syscall"
	"time"

	"github.com/nexusai/nexus-stream/internal/config"
	"github.com/nexusai/nexus-stream/internal/observability"
	"github.com/nexusai/nexus-stream/internal/server"
)

// Version is injected at build time via ldflags
var Version = "dev"

func main() {
	// ── Logger ──────────────────────────────────────────────────────────────
	logger := slog.New(slog.NewJSONHandler(os.Stdout, &slog.HandlerOptions{
		Level: slog.LevelInfo,
	}))
	slog.SetDefault(logger)

	// ── Config ───────────────────────────────────────────────────────────────
	cfg, err := config.Load()
	if err != nil {
		logger.Error("failed to load config", "error", err)
		os.Exit(1)
	}

	// ── OpenTelemetry ────────────────────────────────────────────────────────
	otelShutdown, err := observability.SetupOTel(cfg)
	if err != nil {
		logger.Error("failed to setup OpenTelemetry", "error", err)
		os.Exit(1)
	}
	defer func() {
		ctx, cancel := context.WithTimeout(context.Background(), 5*time.Second)
		defer cancel()
		if err := otelShutdown(ctx); err != nil {
			logger.Error("error shutting down OTel", "error", err)
		}
	}()

	// ── HTTP Server ──────────────────────────────────────────────────────────
	srv := server.New(cfg, logger, Version)
	httpServer := &http.Server{
		Addr:         fmt.Sprintf(":%d", cfg.Port),
		Handler:      srv.Router(),
		ReadTimeout:  30 * time.Second,
		WriteTimeout: 0, // No write timeout for SSE
		IdleTimeout:  120 * time.Second,
	}

	// ── Graceful Shutdown ────────────────────────────────────────────────────
	quit := make(chan os.Signal, 1)
	signal.Notify(quit, syscall.SIGINT, syscall.SIGTERM)

	go func() {
		logger.Info("NexusStream starting",
			"port", cfg.Port,
			"version", Version,
			"environment", cfg.Environment,
		)
		if err := httpServer.ListenAndServe(); err != nil && err != http.ErrServerClosed {
			logger.Error("server error", "error", err)
			os.Exit(1)
		}
	}()

	<-quit
	logger.Info("shutting down NexusStream...")

	ctx, cancel := context.WithTimeout(context.Background(), 30*time.Second)
	defer cancel()

	if err := httpServer.Shutdown(ctx); err != nil {
		logger.Error("forced shutdown", "error", err)
	}

	logger.Info("NexusStream stopped")
}
