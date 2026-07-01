import { useState, useEffect, useCallback } from "react";
import { getDocuments, getStats, reindexAll, reindexOne, deleteDocument } from "../api/client";
import "./Documents.css";

const STATUS_COLOR = {
  Indexed: "success",
  Pending: "warning",
  Failed:  "danger",
  Deleted: "muted",
};

const EXT_ICON = {
  ".pdf":  "📕", ".docx": "📘", ".xlsx": "📗", ".xls": "📗",
  ".csv":  "📊", ".md":   "📝", ".txt":  "📄", ".xml": "🔧",
  ".ps1":  "⚙️",  ".psx":  "⚙️",
};

function fmtSize(bytes) {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1048576) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / 1048576).toFixed(1)} MB`;
}

function fmtDate(dt) {
  if (!dt) return "—";
  return new Date(dt).toLocaleString();
}

export default function Documents() {
  const [docs, setDocs]         = useState([]);
  const [stats, setStats]       = useState(null);
  const [loading, setLoading]   = useState(true);
  const [reindexing, setReindexing] = useState(false);
  const [filter, setFilter]     = useState("");
  const [statusFilter, setStatusFilter] = useState("all");

  const load = useCallback(async () => {
    try {
      const [d, s] = await Promise.all([getDocuments(), getStats()]);
      setDocs(d);
      setStats(s);
    } catch (err) {
      console.error(err);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { load(); }, [load]);

  async function handleReindexAll() {
    setReindexing(true);
    try {
      await reindexAll();
      setTimeout(load, 3000); // reload after a moment
    } finally {
      setReindexing(false);
    }
  }

  async function handleReindexOne(id) {
    await reindexOne(id);
    setTimeout(load, 2000);
  }

  async function handleDelete(id, fileName) {
    if (!confirm(`Remove "${fileName}" from the knowledge base?`)) return;
    await deleteDocument(id);
    load();
  }

  const filtered = docs.filter((d) => {
    const matchText = d.fileName.toLowerCase().includes(filter.toLowerCase());
    const matchStatus = statusFilter === "all" || d.status === statusFilter;
    return matchText && matchStatus;
  });

  return (
    <div className="documents">
      <div className="docs-header">
        <div>
          <h1>Documents</h1>
          {stats && (
            <p className="docs-subtitle">
              {stats.indexedDocuments} indexed · {stats.totalChunks} chunks · {stats.failedDocuments > 0 && <span className="danger">{stats.failedDocuments} failed</span>}
            </p>
          )}
        </div>
        <button className="btn-primary" onClick={handleReindexAll} disabled={reindexing}>
          {reindexing ? "Indexing..." : "⟳ Re-index All"}
        </button>
      </div>

      {stats && (
        <div className="stats-row">
          <StatCard label="Total" value={stats.totalDocuments} />
          <StatCard label="Indexed" value={stats.indexedDocuments} color="success" />
          <StatCard label="Pending" value={stats.pendingDocuments} color="warning" />
          <StatCard label="Failed"  value={stats.failedDocuments}  color="danger" />
          <StatCard label="Chunks"  value={stats.totalChunks} />
        </div>
      )}

      <div className="docs-toolbar">
        <input
          className="search-input"
          placeholder="Filter by name..."
          value={filter}
          onChange={(e) => setFilter(e.target.value)}
        />
        <select
          className="status-select"
          value={statusFilter}
          onChange={(e) => setStatusFilter(e.target.value)}
        >
          <option value="all">All statuses</option>
          <option value="Indexed">Indexed</option>
          <option value="Pending">Pending</option>
          <option value="Failed">Failed</option>
        </select>
        <button className="btn-ghost" onClick={load}>Refresh</button>
      </div>

      {loading ? (
        <p className="loading-msg">Loading documents...</p>
      ) : filtered.length === 0 ? (
        <p className="empty-msg">No documents found. Add files to the watched folder to get started.</p>
      ) : (
        <div className="docs-table-wrap">
          <table className="docs-table">
            <thead>
              <tr>
                <th>File</th>
                <th>Size</th>
                <th>Chunks</th>
                <th>Status</th>
                <th>Last Indexed</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              {filtered.map((doc) => (
                <tr key={doc.id}>
                  <td>
                    <div className="file-cell">
                      <span className="file-icon">{EXT_ICON[doc.fileExtension] ?? "📄"}</span>
                      <div>
                        <p className="file-name">{doc.fileName}</p>
                        <p className="file-path">{doc.filePath}</p>
                      </div>
                    </div>
                  </td>
                  <td className="muted">{fmtSize(doc.fileSizeBytes)}</td>
                  <td className="muted">{doc.chunkCount}</td>
                  <td>
                    <span className={`badge badge-${STATUS_COLOR[doc.status] ?? "muted"}`}>
                      {doc.status}
                    </span>
                    {doc.errorMessage && (
                      <p className="error-msg" title={doc.errorMessage}>⚠️ {doc.errorMessage.slice(0, 60)}</p>
                    )}
                  </td>
                  <td className="muted">{fmtDate(doc.indexedAt)}</td>
                  <td>
                    <button className="btn-ghost btn-sm" onClick={() => handleReindexOne(doc.id)}>
                      Re-index
                    </button>
                    <button className="btn-ghost btn-sm btn-danger" onClick={() => handleDelete(doc.id, doc.fileName)}>
                      Delete
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

function StatCard({ label, value, color }) {
  return (
    <div className="stat-card">
      <p className={`stat-value ${color ? `color-${color}` : ""}`}>{value ?? "—"}</p>
      <p className="stat-label">{label}</p>
    </div>
  );
}
