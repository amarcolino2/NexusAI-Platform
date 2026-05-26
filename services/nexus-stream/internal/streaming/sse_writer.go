package streaming

import (
	"fmt"
	"net/http"
)

// SSEWriter wraps an http.ResponseWriter to provide Server-Sent Events support.
// It handles content-type headers, flushing, and proper SSE event formatting.
type SSEWriter struct {
	w       http.ResponseWriter
	flusher http.Flusher
}

// NewSSEWriter creates a new SSEWriter. Returns an error if the underlying
// ResponseWriter does not support flushing (required for SSE).
func NewSSEWriter(w http.ResponseWriter) (*SSEWriter, error) {
	flusher, ok := w.(http.Flusher)
	if !ok {
		return nil, fmt.Errorf("responsewriter does not support streaming")
	}

	// Set required SSE headers
	w.Header().Set("Content-Type", "text/event-stream")
	w.Header().Set("Cache-Control", "no-cache")
	w.Header().Set("Connection", "keep-alive")
	w.Header().Set("X-Accel-Buffering", "no") // Disable nginx buffering
	w.Header().Set("Access-Control-Allow-Origin", "*")

	return &SSEWriter{w: w, flusher: flusher}, nil
}

// WriteToken streams a single token chunk to the client.
func (s *SSEWriter) WriteToken(token string) error {
	return s.WriteEvent("token", token)
}

// WriteEvent writes a named SSE event with the given data.
func (s *SSEWriter) WriteEvent(event, data string) error {
	_, err := fmt.Fprintf(s.w, "event: %s\ndata: %s\n\n", event, data)
	if err != nil {
		return fmt.Errorf("sse write error: %w", err)
	}
	s.flusher.Flush()
	return nil
}

// WriteDone sends the completion event to signal end of stream.
func (s *SSEWriter) WriteDone(citationsJSON string) error {
	return s.WriteEvent("done", citationsJSON)
}

// WriteError sends an error event to the client.
func (s *SSEWriter) WriteError(message string) error {
	return s.WriteEvent("error", message)
}

// WriteKeepalive sends an empty comment line to keep the connection alive.
func (s *SSEWriter) WriteKeepalive() error {
	_, err := fmt.Fprintf(s.w, ": keepalive\n\n")
	if err != nil {
		return fmt.Errorf("sse keepalive error: %w", err)
	}
	s.flusher.Flush()
	return nil
}
