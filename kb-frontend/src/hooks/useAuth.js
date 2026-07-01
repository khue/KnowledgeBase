import { useState, useEffect } from "react";

const BASE = import.meta.env.VITE_API_URL || "http://localhost:5000/api";

export function useAuth() {
  const [user, setUser]       = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError]     = useState(null);   // "forbidden" | "network" | null

  useEffect(() => {
    fetch(`${BASE}/auth/me`, {
      credentials: "include",   // required — sends Windows credentials to the API
    })
      .then((res) => {
        if (res.status === 401) throw new Error("unauthenticated");
        if (res.status === 403) throw new Error("forbidden");
        if (!res.ok) throw new Error("network");
        return res.json();
      })
      .then((data) => setUser(data))
      .catch((err) => setError(err.message))
      .finally(() => setLoading(false));
  }, []);

  return { user, loading, error };
}
