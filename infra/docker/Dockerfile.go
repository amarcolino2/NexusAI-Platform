# ── Stage 1: Build ────────────────────────────────────────────────────────────
FROM golang:1.23-alpine AS builder
WORKDIR /app

RUN apk add --no-cache git

COPY go.mod go.sum ./
RUN go mod download

COPY . .
RUN CGO_ENABLED=0 GOOS=linux go build \
    -ldflags="-s -w" \
    -o nexus-stream \
    ./cmd/nexus-stream

# ── Stage 2: Runtime ──────────────────────────────────────────────────────────
FROM scratch
WORKDIR /app

COPY --from=builder /etc/ssl/certs/ca-certificates.crt /etc/ssl/certs/
COPY --from=builder /app/nexus-stream .

EXPOSE 8080

ENTRYPOINT ["/app/nexus-stream"]
