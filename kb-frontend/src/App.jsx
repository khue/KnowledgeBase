import { useState } from "react";
import Chat from "./components/Chat";
import Documents from "./components/Documents";
import AccessDenied from "./components/AccessDenied";
import { useAuth } from "./hooks/useAuth";
import "./App.css";

export default function App() {
  const [tab, setTab] = useState("chat");
  const { user, loading, error } = useAuth();

  if (loading) {
    return (
      <div className="app-loading">
        <div className="spinner" />
        <p>Authenticating...</p>
      </div>
    );
  }

  if (error || !user) {
    return <AccessDenied error={error} />;
  }

  return (
    <div className="app">
      <aside className="sidebar">
        <div className="logo">
          <span className="logo-icon">⬡</span>
          <span className="logo-text">KnowledgeBase</span>
        </div>

        <nav className="nav">
          <button
            className={`nav-item ${tab === "chat" ? "active" : ""}`}
            onClick={() => setTab("chat")}
          >
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
              <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"/>
            </svg>
            Ask a Question
          </button>
          <button
            className={`nav-item ${tab === "docs" ? "active" : ""}`}
            onClick={() => setTab("docs")}
          >
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
              <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/>
              <polyline points="14 2 14 8 20 8"/>
            </svg>
            Documents
          </button>
        </nav>

        {/* User badge at bottom of sidebar */}
        <div className="user-badge">
          <div className="user-avatar">
            {user.username.charAt(0).toUpperCase()}
          </div>
          <div className="user-info">
            <p className="user-name">{user.username}</p>
            <p className="user-domain">{user.domain}</p>
          </div>
        </div>
      </aside>

      <main className="main">
        {tab === "chat" ? <Chat user={user} /> : <Documents />}
      </main>
    </div>
  );
}
