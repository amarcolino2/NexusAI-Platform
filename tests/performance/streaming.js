import { check } from "k6";
import { Rate, Trend } from "k6/metrics";

// k6 does not have a built-in SSE client; we use a long-polling HTTP GET
// against the NexusStream /stream/{jobId} endpoint and read chunked data.
import http from "k6/http";

const timeToFirstToken = new Trend("ttft_ms", true);
const streamErrors = new Rate("stream_error_rate");

export const options = {
  scenarios: {
    stream_load: {
      executor: "ramping-vus",
      stages: [
        { duration: "30s", target: 20 },
        { duration: "1m",  target: 20 },
        { duration: "30s", target: 0 },
      ],
    },
  },
  thresholds: {
    ttft_ms:           ["p(95)<1500"],  // time-to-first-token < 1.5 s
    stream_error_rate: ["rate<0.02"],
  },
};

const API_URL    = __ENV.API_URL    || "http://localhost:5000";
const STREAM_URL = __ENV.STREAM_URL || "http://localhost:8080";

export function setup() {
  const email = `k6-stream-${Date.now()}@nexusai.test`;
  const password = "K6Stream#456!";

  const reg = http.post(
    `${API_URL}/api/v1/auth/register`,
    JSON.stringify({ email, password, displayName: "k6 Stream", workspaceName: "k6 Stream WS" }),
    { headers: { "Content-Type": "application/json" } }
  );
  check(reg, { "registered": (r) => r.status === 201 });
  const { accessToken } = reg.json();

  const kb = http.post(
    `${API_URL}/api/v1/knowledge-bases`,
    JSON.stringify({ name: "Stream KB", description: "Streaming perf test" }),
    { headers: { "Content-Type": "application/json", Authorization: `Bearer ${accessToken}` } }
  );
  const kbId = kb.json("id");

  const conv = http.post(
    `${API_URL}/api/v1/conversations`,
    JSON.stringify({ title: "Stream Conversation", knowledgeBaseId: kbId }),
    { headers: { "Content-Type": "application/json", Authorization: `Bearer ${accessToken}` } }
  );

  return { token: accessToken, conversationId: conv.json("id") };
}

export default function (data) {
  const { token, conversationId } = data;

  // Submit a message — response contains the jobId for SSE streaming
  const msgRes = http.post(
    `${API_URL}/api/v1/conversations/${conversationId}/messages`,
    JSON.stringify({ content: "Summarize the knowledge base." }),
    { headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` } }
  );

  const submitted = check(msgRes, { "job submitted 202": (r) => r.status === 202 });
  if (!submitted) {
    streamErrors.add(1);
    return;
  }

  const { jobId } = msgRes.json();

  // Open the SSE stream — measure time to first received byte
  const start = Date.now();
  const streamRes = http.get(`${STREAM_URL}/stream/${jobId}`, {
    headers: { Accept: "text/event-stream" },
    timeout: "30s",
  });

  timeToFirstToken.add(Date.now() - start);

  const ok = check(streamRes, { "stream 200": (r) => r.status === 200 });
  streamErrors.add(!ok);
}
