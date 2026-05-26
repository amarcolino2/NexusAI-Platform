import http from "k6/http";
import { check, sleep } from "k6";
import { Trend, Rate } from "k6/metrics";

// ── Custom metrics ─────────────────────────────────────────────────────────────
const ragLatency = new Trend("rag_latency_ms", true);
const errorRate = new Rate("error_rate");

// ── Options ───────────────────────────────────────────────────────────────────
export const options = {
  stages: [
    { duration: "30s", target: 10 },   // ramp up to 10 VUs
    { duration: "2m",  target: 10 },   // steady load
    { duration: "30s", target: 50 },   // spike
    { duration: "1m",  target: 50 },   // sustain spike
    { duration: "30s", target: 0 },    // ramp down
  ],
  thresholds: {
    http_req_duration:  ["p(95)<3000"],  // 95th percentile under 3 s
    rag_latency_ms:     ["p(99)<5000"],  // 99th percentile under 5 s
    error_rate:         ["rate<0.01"],   // less than 1% errors
  },
};

const BASE_URL = __ENV.BASE_URL || "http://localhost:5000";

// ── Setup: create a user + conversation ──────────────────────────────────────
export function setup() {
  const email = `k6-perf-${Date.now()}@nexusai.test`;
  const password = "K6Performance#123!";

  const reg = http.post(
    `${BASE_URL}/api/v1/auth/register`,
    JSON.stringify({ email, password, displayName: "k6 User", workspaceName: "k6 Workspace" }),
    { headers: { "Content-Type": "application/json" } }
  );
  check(reg, { "register 201": (r) => r.status === 201 });
  const { accessToken } = reg.json();

  const kb = http.post(
    `${BASE_URL}/api/v1/knowledge-bases`,
    JSON.stringify({ name: "k6 KB", description: "Performance test KB" }),
    { headers: { "Content-Type": "application/json", Authorization: `Bearer ${accessToken}` } }
  );
  check(kb, { "kb created": (r) => r.status === 201 });
  const kbId = kb.json("id");

  const conv = http.post(
    `${BASE_URL}/api/v1/conversations`,
    JSON.stringify({ title: "k6 Conversation", knowledgeBaseId: kbId }),
    { headers: { "Content-Type": "application/json", Authorization: `Bearer ${accessToken}` } }
  );
  check(conv, { "conv created": (r) => r.status === 201 });

  return { token: accessToken, conversationId: conv.json("id") };
}

// ── Virtual user scenario ─────────────────────────────────────────────────────
export default function (data) {
  const { token, conversationId } = data;

  const start = Date.now();
  const res = http.post(
    `${BASE_URL}/api/v1/conversations/${conversationId}/messages`,
    JSON.stringify({ content: "What is the main topic of this knowledge base?" }),
    { headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` } }
  );
  ragLatency.add(Date.now() - start);

  const ok = check(res, {
    "message accepted": (r) => r.status === 202,
  });
  errorRate.add(!ok);

  sleep(1);
}
