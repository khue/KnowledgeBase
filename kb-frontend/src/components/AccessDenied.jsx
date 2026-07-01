import "./AccessDenied.css";

export default function AccessDenied({ error }) {
  const isNetworkError = error === "network";

  return (
    <div className="access-denied">
      <div className="ad-card">
        <div className="ad-icon">{isNetworkError ? "⚠️" : "🔒"}</div>
        <h1 className="ad-title">
          {isNetworkError ? "Cannot reach server" : "Access Denied"}
        </h1>
        <p className="ad-message">
          {isNetworkError
            ? "The API server is unreachable. Make sure the backend is running and accessible."
            : "Your account does not have permission to access this application. Contact your administrator to be added to the required Active Directory group."}
        </p>
        {!isNetworkError && (
          <p className="ad-hint">
            Required group: <code>DOMAIN\KnowledgeBase-Users</code>
          </p>
        )}
      </div>
    </div>
  );
}
