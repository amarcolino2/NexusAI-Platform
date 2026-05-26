"use client";

import { useEffect, useState } from "react";
import { useRouter, useParams } from "next/navigation";
import ChatWindow from "@/components/ChatWindow";
import { getConversations, type Conversation } from "@/lib/api";

export default function ConversationPage() {
  const router = useRouter();
  const params = useParams<{ id: string }>();
  const [token, setToken] = useState<string | null>(null);
  const [conversation, setConversation] = useState<Conversation | null>(null);

  useEffect(() => {
    const t = localStorage.getItem("nexusai_access_token");
    if (!t) { router.push("/login"); return; }
    setToken(t);
    getConversations(t)
      .then((convs) => {
        const found = convs.find((c) => c.id === params.id) ?? null;
        setConversation(found);
      })
      .catch(() => router.push("/dashboard"));
  }, [params.id, router]);

  if (!token || !conversation) {
    return (
      <div className="flex min-h-screen items-center justify-center">
        <p className="text-gray-400">Loading conversation…</p>
      </div>
    );
  }

  return (
    <div className="flex h-screen flex-col">
      <header className="border-b border-gray-200 bg-white px-6 py-4">
        <div className="mx-auto flex max-w-4xl items-center gap-4">
          <button onClick={() => router.back()} className="text-sm text-gray-500 hover:text-gray-700">
            ← Back
          </button>
          <h1 className="font-semibold text-gray-900">{conversation.title}</h1>
        </div>
      </header>

      <div className="mx-auto flex w-full max-w-4xl flex-1 flex-col overflow-hidden">
        <ChatWindow
          conversationId={conversation.id}
          initialMessages={conversation.messages}
          accessToken={token}
        />
      </div>
    </div>
  );
}
