namespace KnowledgeBase.API.Models;

public class IndexedDocument
{
    public int Id { get; set; }
    public string FilePath { get; set; } = "";
    public string FileName { get; set; } = "";
    public string FileExtension { get; set; } = "";
    public long FileSizeBytes { get; set; }
    public string FileHash { get; set; } = "";   // SHA256 — re-index only when changed
    public DateTime LastModified { get; set; }
    public DateTime IndexedAt { get; set; }
    public IndexStatus Status { get; set; } = IndexStatus.Pending;
    public string? ErrorMessage { get; set; }
    public int ChunkCount { get; set; }

    public ICollection<DocumentChunk> Chunks { get; set; } = [];
}

public enum IndexStatus { Pending, Indexed, Failed, Deleted }

public class DocumentChunk
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public int ChunkIndex { get; set; }
    public string Content { get; set; } = "";
    public string EmbeddingJson { get; set; } = "[]";   // float[] serialized as JSON
    public IndexedDocument? Document { get; set; }
}

// --- API contracts ---

public record QueryRequest(string Question, int? TopK = null);

public record QueryResponse(
    string Answer,
    List<SourceCitation> Sources,
    int TokensUsed
);

public record SourceCitation(
    int DocumentId,
    string FileName,
    string FilePath,
    string Excerpt
);

public record DocumentDto(
    int Id,
    string FileName,
    string FilePath,
    string FileExtension,
    long FileSizeBytes,
    DateTime LastModified,
    DateTime IndexedAt,
    IndexStatus Status,
    int ChunkCount,
    string? ErrorMessage
);

public record IndexStatsDto(
    int TotalDocuments,
    int IndexedDocuments,
    int PendingDocuments,
    int FailedDocuments,
    int TotalChunks,
    DateTime? LastIndexedAt
);
