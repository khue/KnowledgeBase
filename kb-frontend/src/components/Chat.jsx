import { useState, useRef, useEffect } from "react";
import { askQuestion } from "../api/client";
import "./Chat.css";

export default function Chat() {
  const [messages, setMessages] = useState([
    {
      id: 0,
      role: "assistant",
      text: "Hello! Ask me anything about the knowledge base. I'll find the most relevant documents and give you a grounded answer.",
      sources: [],
    },
  ]);
  const [input, setInput] = useState("");
  const [loading, setLoading] = useState(false);
  const bottomRef = useRef(null);

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: "smooth" });
  }, [messages]);

  async function handleSend() {
    const q = input.trim();
    if (!q || loading) return;

    const userMsg = { id: Date.now(), role: "user", text: q };
    setMessages((m) => [...m, userMsg]);
    setInput("");
    setLoading(true);

    try {
      const data = await askQuestion(q);
      setMessages((m) => [
        ...m,
        {
          id: Date.now() + 1,
          role: "assistant",
          text: data.answer,
          sources: data.sources || [],
          tokens: data.tokensUsed,
        },
      ]);
    } catch (err) {
      setMessages((m) => [
        ...m,
        {
          id: Date.now() + 1,
          role: "assistant",
          text: `⚠️ Error: ${err.message}`,
          sources: [],
          isError: true,
        },
      ]);
    } finally {
      setLoading(false);
    }
  }

  function handleKey(e) {
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      handleSend();
    }
  }

  return (
    <div className="chat">
      <div className="chat-header">
        <h1>Ask the Knowledge Base</h1>
        <span className="chat-hint">Powered by Ollama + Claude</span>
      </div>

      <div className="chat-messages">
        {messages.map((msg) => (
          <div key={msg.id} className={`msg msg-${msg.role} ${msg.isError ? "msg-error" : ""}`}>
            <div className="msg-bubble">
              <p className="msg-text">{msg.text}</p>
              {msg.sources?.length > 0 && (
                <div className="sources">
                  <p className="sources-label">Sources</p>
                  {msg.sources.map((s) => (
                    <div key={s.documentId} className="source-item">
                      <span className="source-icon">📄</span>
                      <div>
                        <p className="source-name">{s.fileName}</p>
                        <p className="source-excerpt">{s.excerpt}</p>
                      </div>
                    </div>
                  ))}
                </div>
              )}
              {msg.tokens > 0 && (
                <p className="msg-meta">{msg.tokens} tokens</p>
              )}
            </div>
          </div>
        ))}

        {loading && (
          <div className="msg msg-assistant">
            <div className="msg-bubble">
              <div className="typing">
                <span/><span/><span/>
              </div>
            </div>
          </div>
        )}
        <div ref={bottomRef} />
      </div>

      <div className="chat-input-area">
        <textarea
          className="chat-input"
          value={input}
          onChange={(e) => setInput(e.target.value)}
          onKeyDown={handleKey}
          placeholder="Ask a question... (Enter to send, Shift+Enter for new line)"
          rows={1}
          disabled={loading}
        />
        <button className="send-btn" onClick={handleSend} disabled={loading || !input.trim()}>
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
            <line x1="22" y1="2" x2="11" y2="13"/>
            <polygon points="22 2 15 22 11 13 2 9 22 2"/>
          </svg>
        </button>
      </div>
    </div>
  );
}
