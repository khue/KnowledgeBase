const BASE = import.meta.env.VITE_API_URL || "http://localhost:5000/api";

// All requests include credentials so Windows Auth token is passed through
const opts = { credentials: "include" };

export async function askQuestion(question, topK = 5) {
  const res = await fetch(`${BASE}/query`, {
    ...opts,
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ question, topK }),
  });
  if (!res.ok) throw new Error(`Query failed: ${res.statusText}`);
  return res.json();
}

export async function getDocuments() {
  const res = await fetch(`${BASE}/documents`, opts);
  if (!res.ok) throw new Error("Failed to load documents");
  return res.json();
}

export async function getStats() {
  const res = await fetch(`${BASE}/documents/stats`, opts);
  if (!res.ok) throw new Error("Failed to load stats");
  return res.json();
}

export async function reindexAll() {
  const res = await fetch(`${BASE}/documents/reindex`, { ...opts, method: "POST" });
  if (!res.ok) throw new Error("Reindex failed");
  return res.json();
}

export async function reindexOne(id) {
  const res = await fetch(`${BASE}/documents/reindex/${id}`, { ...opts, method: "POST" });
  if (!res.ok) throw new Error("Reindex failed");
  return res.json();
}

export async function deleteDocument(id) {
  const res = await fetch(`${BASE}/documents/${id}`, { ...opts, method: "DELETE" });
  if (!res.ok) throw new Error("Delete failed");
}
