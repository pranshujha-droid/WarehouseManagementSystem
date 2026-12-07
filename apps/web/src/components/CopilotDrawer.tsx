import React, { useState } from 'react';
import { Bot, Send, X } from 'lucide-react';
import { apiFetch } from '../api/client';
import type { AgentChatResponse } from '../types/wms';

interface Message {
  role: 'user' | 'assistant';
  agentName?: string;
  text: string;
}

export function CopilotDrawer({ open, onClose }: { open: boolean; onClose: () => void }) {
  const [prompt, setPrompt] = useState('');
  const [loading, setLoading] = useState(false);
  const [messages, setMessages] = useState<Message[]>([
    {
      role: 'assistant',
      agentName: 'PharmaInventoryCopilot',
      text: 'Hello! Ask me about expiring batches, FEFO pick proposals, SOP guidance, or cold-chain excursions.'
    }
  ]);

  if (!open) return null;

  const sendPrompt = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!prompt.trim() || loading) return;

    const userMsg = prompt.trim();
    setPrompt('');
    setMessages((prev) => [...prev, { role: 'user', text: userMsg }]);
    setLoading(true);

    try {
      const res = await apiFetch<AgentChatResponse>('/api/agents/copilot/chat', {
        method: 'POST',
        body: JSON.stringify({ prompt: userMsg })
      });
      setMessages((prev) => [
        ...prev,
        { role: 'assistant', agentName: res.agentName, text: res.reply }
      ]);
    } catch (err) {
      setMessages((prev) => [
        ...prev,
        {
          role: 'assistant',
          agentName: 'Error',
          text: err instanceof Error ? err.message : 'Failed to reach AI Copilot'
        }
      ]);
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="fixed inset-y-0 right-0 z-50 w-96 bg-white shadow-2xl border-l flex flex-col">
      <div className="p-4 border-b flex items-center justify-between bg-indigo-600 text-white">
        <div className="flex items-center gap-2 font-semibold">
          <Bot className="w-5 h-5" />
          PharmaWMS AI Copilot
        </div>
        <button onClick={onClose} className="hover:opacity-80">
          <X className="w-5 h-5" />
        </button>
      </div>

      <div className="flex-1 p-4 overflow-y-auto space-y-3 bg-slate-50">
        {messages.map((m, i) => (
          <div
            key={i}
            className={`p-3 rounded-lg text-sm ${
              m.role === 'user'
                ? 'bg-indigo-600 text-white ml-8'
                : 'bg-white border text-slate-800 mr-6 shadow-sm'
            }`}
          >
            {m.agentName && (
              <div className="text-[10px] font-semibold uppercase tracking-wider text-indigo-600 mb-1">
                {m.agentName}
              </div>
            )}
            <div className="whitespace-pre-wrap">{m.text}</div>
          </div>
        ))}
        {loading && <div className="text-xs text-slate-500 italic">Thinking with MAF tools...</div>}
      </div>

      <form onSubmit={sendPrompt} className="p-3 border-t flex gap-2 bg-white">
        <input
          value={prompt}
          onChange={(e) => setPrompt(e.target.value)}
          placeholder="Ask about FEFO, expiry, or SOPs..."
          className="flex-1 border rounded-lg px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-indigo-500"
        />
        <button
          type="submit"
          disabled={loading}
          className="px-3 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-700 text-white disabled:opacity-50"
        >
          <Send className="w-4 h-4" />
        </button>
      </form>
    </div>
  );
}
