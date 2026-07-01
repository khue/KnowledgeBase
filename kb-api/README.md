# AI-Powered Knowledge Base

A RAG (Retrieval-Augmented Generation) knowledge base that watches a networked folder,
indexes documents into MSSQL, and answers questions using Ollama embeddings + Claude.

---

## Architecture

```
Networked Folder (UNC path)
    ↓  FileWatcherService (detects add/change/delete)
    ↓  TextExtractorService (extracts plain text)
    ↓  DocumentIndexService (chunks text, SHA256 change detection)
    ↓  EmbeddingService (Ollama nomic-embed-text → 768-dim vectors)
    ↓  VectorStoreService (stores float[] as JSON in MSSQL)
    
User Question (React UI)
    ↓  EmbeddingService (embed the question)
    ↓  VectorStoreService (cosine similarity → top 5 chunks)
    ↓  QueryService (build prompt + call Claude)
    ↓  Answer + source citations → React UI
```

---

## Prerequisites

| Tool | Version | Notes |
|------|---------|-------|
| .NET SDK | 8.0+ | https://dotnet.microsoft.com |
| SQL Server | 2019+ | Any edition |
| Node.js | 18+ | For React frontend |
| Ollama | Latest | https://ollama.com |

---

## Backend Setup

### 1. Install Ollama and pull the embedding model

```bash
# Download from https://ollama.com and install, then:
ollama pull nomic-embed-text

# Verify it's working:
ollama run nomic-embed-text
```

### 2. Configure appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=YOUR_SERVER;Database=KnowledgeBase;Trusted_Connection=True;TrustServerCertificate=True;"
  },
  "Anthropic": {
    "ApiKey": "YOUR_ANTHROPIC_API_KEY"
  },
  "Ollama": {
    "BaseUrl": "http://localhost:11434/"
  },
  "KnowledgeBase": {
    "WatchedFolderPath": "\\\\server\\share\\knowledgebase",
    "SupportedExtensions": [ ".txt", ".md", ".pdf", ".docx", ".xls", ".xlsx", ".csv", ".xml", ".ps1", ".psx" ],
    "ChunkSize": 500,
    "ChunkOverlap": 50,
    "TopKResults": 5,
    "EmbeddingModel": "nomic-embed-text",
    "ChatModel": "claude-sonnet-4-20250514"
  }
}
```

> **Tip:** For production, store the Anthropic API key in environment variables or
> .NET User Secrets — not in appsettings.json.
>
> ```bash
> dotnet user-secrets set "Anthropic:ApiKey" "sk-ant-..."
> ```

### 3. Restore packages and run migrations

```bash
cd KnowledgeBase.API

dotnet restore

# This creates the Documents and Chunks tables in SQL Server:
dotnet ef database update

# Run the API:
dotnet run
```

The API will start on `http://localhost:5000`.
On first startup it automatically indexes any existing files in the watched folder.

---

## Frontend Setup

```bash
cd kb-frontend

# Install dependencies
npm install

# Copy .env and set the API URL if needed (default: http://localhost:5000/api)
cp .env.example .env

# Start dev server
npm run dev
```

Frontend runs at `http://localhost:5173`.

---

## Supported File Types

| Extension | Extraction method |
|-----------|------------------|
| `.txt`, `.md`, `.csv`, `.xml`, `.ps1`, `.psx` | Plain text read |
| `.pdf` | PdfPig |
| `.docx` | DocumentFormat.OpenXml |
| `.xls`, `.xlsx` | ExcelDataReader (sheet names preserved as context) |

---

## API Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/query` | Ask a question, get an answer + sources |
| GET | `/api/documents` | List all indexed documents |
| GET | `/api/documents/stats` | Index statistics |
| POST | `/api/documents/reindex` | Trigger full re-index |
| POST | `/api/documents/reindex/{id}` | Re-index a single document |
| DELETE | `/api/documents/{id}` | Remove document from index |

### Example query request

```json
POST /api/query
{
  "question": "What is the vacation policy for full-time employees?",
  "topK": 5
}
```

### Example query response

```json
{
  "answer": "According to the HR Policy document, full-time employees receive 15 days of vacation per year...",
  "sources": [
    {
      "documentId": 12,
      "fileName": "HR_Policy_2024.xlsx",
      "filePath": "\\\\server\\share\\kb\\HR_Policy_2024.xlsx",
      "excerpt": "[Sheet: Vacation Policy] Employee: Full-time | Days Allowed: 15..."
    }
  ],
  "tokensUsed": 312
}
```

---

## How Change Detection Works

Every file is hashed with SHA256 when indexed. When the FileWatcher detects a change,
the new hash is compared to the stored one. If they match, the file is skipped —
no re-embedding needed. Only genuinely changed files consume Ollama/Claude resources.

---

## Scaling Beyond ~5,000 Documents

The current in-memory cosine search loads all chunk vectors from SQL Server and ranks
them in-memory. This is fast and simple for small-to-medium knowledge bases.

When you're ready to scale up, the `VectorStoreService` can be swapped for:

- **Qdrant** (Docker container, handles millions of vectors)
- **SQL Server 2022+** native `VECTOR` column type with `VECTOR_DISTANCE()`

The rest of the codebase (controllers, services, React) stays unchanged.
