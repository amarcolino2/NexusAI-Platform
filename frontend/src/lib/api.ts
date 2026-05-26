const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000";
const STREAM_URL = process.env.NEXT_PUBLIC_STREAM_URL ?? "http://localhost:8080";

// ── Auth ──────────────────────────────────────────────────────────────────────

export interface AuthTokens {
  accessToken: string;
  refreshToken: string;
  expiresIn: number;
}

export interface UserProfile {
  id: string;
  email: string;
  displayName: string;
  workspaceId: string;
  createdAt: string;
}

export async function register(
  email: string,
  password: string,
  displayName: string,
  workspaceName: string
): Promise<AuthTokens> {
  return post<AuthTokens>("/api/v1/auth/register", {
    email,
    password,
    displayName,
    workspaceName,
  });
}

export async function login(
  email: string,
  password: string
): Promise<AuthTokens> {
  return post<AuthTokens>("/api/v1/auth/login", { email, password });
}

export async function getMe(token: string): Promise<UserProfile> {
  return get<UserProfile>("/api/v1/auth/me", token);
}

// ── Knowledge Bases ───────────────────────────────────────────────────────────

export interface KnowledgeBase {
  id: string;
  name: string;
  description: string;
  workspaceId: string;
  documentCount: number;
  createdAt: string;
}

export async function getKnowledgeBases(token: string): Promise<KnowledgeBase[]> {
  return get<KnowledgeBase[]>("/api/v1/knowledge-bases", token);
}

export async function createKnowledgeBase(
  token: string,
  name: string,
  description: string
): Promise<KnowledgeBase> {
  return post<KnowledgeBase>("/api/v1/knowledge-bases", { name, description }, token);
}

// ── Conversations ─────────────────────────────────────────────────────────────

export interface Message {
  id: string;
  role: "User" | "Assistant" | "System";
  content: string;
  createdAt: string;
}

export interface Conversation {
  id: string;
  title: string;
  knowledgeBaseId: string;
  messages: Message[];
  createdAt: string;
}

export async function getConversations(token: string): Promise<Conversation[]> {
  return get<Conversation[]>("/api/v1/conversations", token);
}

export async function createConversation(
  token: string,
  title: string,
  knowledgeBaseId: string
): Promise<Conversation> {
  return post<Conversation>("/api/v1/conversations", { title, knowledgeBaseId }, token);
}

export async function sendMessage(
  token: string,
  conversationId: string,
  content: string
): Promise<{ jobId: string }> {
  return post<{ jobId: string }>(
    `/api/v1/conversations/${conversationId}/messages`,
    { content },
    token
  );
}

// ── SSE Streaming ─────────────────────────────────────────────────────────────

export function streamResponse(
  jobId: string,
  onToken: (token: string) => void,
  onDone: () => void,
  onError: (err: Event) => void
): () => void {
  const url = `${STREAM_URL}/stream/${jobId}`;
  const source = new EventSource(url);

  source.addEventListener("token", (e) => {
    onToken((e as MessageEvent).data);
  });

  source.addEventListener("done", () => {
    source.close();
    onDone();
  });

  source.onerror = (err) => {
    source.close();
    onError(err);
  };

  return () => source.close();
}

// ── HTTP Helpers ──────────────────────────────────────────────────────────────

async function get<T>(path: string, token?: string): Promise<T> {
  const res = await fetch(`${API_URL}${path}`, {
    headers: buildHeaders(token),
  });
  return handleResponse<T>(res);
}

async function post<T>(path: string, body: unknown, token?: string): Promise<T> {
  const res = await fetch(`${API_URL}${path}`, {
    method: "POST",
    headers: { "Content-Type": "application/json", ...buildHeaders(token) },
    body: JSON.stringify(body),
  });
  return handleResponse<T>(res);
}

function buildHeaders(token?: string): Record<string, string> {
  return token ? { Authorization: `Bearer ${token}` } : {};
}

async function handleResponse<T>(res: Response): Promise<T> {
  if (!res.ok) {
    const text = await res.text().catch(() => res.statusText);
    throw new Error(`${res.status}: ${text}`);
  }
  return res.json() as Promise<T>;
}
