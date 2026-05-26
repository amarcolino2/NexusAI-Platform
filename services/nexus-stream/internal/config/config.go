package config

import (
	"fmt"
	"os"
	"strconv"
	"time"
)

// Config holds all configuration for NexusStream.
// Values are loaded from environment variables.
type Config struct {
	// Server
	Port        int    `json:"port"`
	Environment string `json:"environment"`

	// Redis
	RedisURL      string `json:"-"`
	RedisPassword string `json:"-"`

	// OpenAI
	OpenAIAPIKey string `json:"-"`

	// Auth — RS256 public key for JWT validation (shared with .NET API)
	JWTPublicKeyPath string `json:"jwtPublicKeyPath"`

	// API
	APIBaseURL string `json:"apiBaseURL"`

	// Worker Pool
	WorkerPoolSize  int `json:"workerPoolSize"`
	JobQueueBuffer  int `json:"jobQueueBuffer"`

	// SSE
	SSEKeepaliveInterval time.Duration `json:"sseKeepaliveInterval"`

	// Observability
	OTELEndpoint   string `json:"otelEndpoint"`
	ServiceName    string `json:"serviceName"`
	ServiceVersion string `json:"serviceVersion"`
}

// Load reads configuration from environment variables with sensible defaults.
func Load() (*Config, error) {
	cfg := &Config{
		Port:                 getEnvInt("STREAM_PORT", 8081),
		Environment:          getEnv("ENVIRONMENT", "development"),
		RedisURL:             getEnv("REDIS_URL", "localhost:6379"),
		RedisPassword:        getEnv("REDIS_PASSWORD", ""),
		OpenAIAPIKey:         getEnv("OPENAI_API_KEY", ""),
		JWTPublicKeyPath:     getEnv("JWT_PUBLIC_KEY_PATH", "./keys/public.pem"),
		APIBaseURL:           getEnv("API_BASE_URL", "http://localhost:5000"),
		WorkerPoolSize:       getEnvInt("WORKER_POOL_SIZE", 50),
		JobQueueBuffer:       getEnvInt("JOB_QUEUE_BUFFER", 1000),
		SSEKeepaliveInterval: getEnvDuration("SSE_KEEPALIVE_INTERVAL_SECONDS", 15*time.Second),
		OTELEndpoint:         getEnv("STREAM_OTEL_ENDPOINT", "http://localhost:4317"),
		ServiceName:          getEnv("OTEL_SERVICE_NAME", "nexus-stream"),
		ServiceVersion:       getEnv("OTEL_SERVICE_VERSION", "dev"),
	}

	if cfg.OpenAIAPIKey == "" {
		return nil, fmt.Errorf("OPENAI_API_KEY is required")
	}

	return cfg, nil
}

func getEnv(key, defaultVal string) string {
	if v := os.Getenv(key); v != "" {
		return v
	}
	return defaultVal
}

func getEnvInt(key string, defaultVal int) int {
	v := os.Getenv(key)
	if v == "" {
		return defaultVal
	}
	i, err := strconv.Atoi(v)
	if err != nil {
		return defaultVal
	}
	return i
}

func getEnvDuration(key string, defaultVal time.Duration) time.Duration {
	v := os.Getenv(key)
	if v == "" {
		return defaultVal
	}
	seconds, err := strconv.Atoi(v)
	if err != nil {
		return defaultVal
	}
	return time.Duration(seconds) * time.Second
}
