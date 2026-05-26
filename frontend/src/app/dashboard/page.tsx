"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { getKnowledgeBases, getConversations, type KnowledgeBase, type Conversation } from "@/lib/api";
import Link from "next/link";

export default function DashboardPage() {
  const router = useRouter();
  const [token, setToken] = useState<string | null>(null);
  const [knowledgeBases, setKnowledgeBases] = useState<KnowledgeBase[]>([]);
  const [conversations, setConversations] = useState<Conversation[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    const t = localStorage.getItem("nexusai_access_token");
    if (!t) {
      router.push("/login");
      return;
    }
    setToken(t);
    Promise.all([getKnowledgeBases(t), getConversations(t)])
      .then(([kbs, convs]) => {
        setKnowledgeBases(kbs);
        setConversations(convs);
      })
      .finally(() => setLoading(false));
  }, [router]);

  if (loading) {
    return (
      <div className="flex min-h-screen items-center justify-center">
        <p className="text-gray-500">Loading…</p>
      </div>
    );
  }

  return (
    <div className="min-h-screen bg-gray-50">
      <header className="border-b border-gray-200 bg-white px-6 py-4">
        <div className="mx-auto flex max-w-5xl items-center justify-between">
          <h1 className="text-lg font-semibold text-gray-900">NexusAI Platform</h1>
          <button
            onClick={() => {
              localStorage.clear();
              router.push("/login");
            }}
            className="text-sm text-gray-500 hover:text-gray-700"
          >
            Sign out
          </button>
        </div>
      </header>

      <main className="mx-auto max-w-5xl px-6 py-8">
        {/* Knowledge Bases */}
        <section>
          <div className="flex items-center justify-between">
            <h2 className="text-xl font-semibold text-gray-900">Knowledge Bases</h2>
            <Link
              href="/dashboard/knowledge-bases/new"
              className="rounded-lg bg-indigo-600 px-3 py-1.5 text-sm font-semibold text-white hover:bg-indigo-500"
            >
              + New
            </Link>
          </div>
          <div className="mt-4 grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            {knowledgeBases.map((kb) => (
              <Link
                key={kb.id}
                href={`/dashboard/knowledge-bases/${kb.id}`}
                className="rounded-xl border border-gray-200 bg-white p-4 shadow-sm hover:border-indigo-300"
              >
                <p className="font-medium text-gray-900">{kb.name}</p>
                <p className="mt-1 text-sm text-gray-500">{kb.documentCount} documents</p>
              </Link>
            ))}
            {knowledgeBases.length === 0 && (
              <p className="col-span-3 text-sm text-gray-400">No knowledge bases yet.</p>
            )}
          </div>
        </section>

        {/* Conversations */}
        <section className="mt-10">
          <div className="flex items-center justify-between">
            <h2 className="text-xl font-semibold text-gray-900">Conversations</h2>
            <Link
              href="/dashboard/conversations/new"
              className="rounded-lg bg-indigo-600 px-3 py-1.5 text-sm font-semibold text-white hover:bg-indigo-500"
            >
              + New Chat
            </Link>
          </div>
          <div className="mt-4 space-y-2">
            {conversations.map((conv) => (
              <Link
                key={conv.id}
                href={`/dashboard/conversations/${conv.id}`}
                className="flex items-center justify-between rounded-xl border border-gray-200 bg-white px-4 py-3 shadow-sm hover:border-indigo-300"
              >
                <p className="font-medium text-gray-900">{conv.title}</p>
                <p className="text-xs text-gray-400">
                  {new Date(conv.createdAt).toLocaleDateString()}
                </p>
              </Link>
            ))}
            {conversations.length === 0 && (
              <p className="text-sm text-gray-400">No conversations yet.</p>
            )}
          </div>
        </section>
      </main>
    </div>
  );
}
