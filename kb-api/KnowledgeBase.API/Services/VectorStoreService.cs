using KnowledgeBase.API.Data;
using KnowledgeBase.API.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace KnowledgeBase.API.Services;

/// <summary>
/// Stores document chunks + embeddings in MSSQL and performs similarity search.
/// 
/// Strategy: embeddings are stored as JSON float arrays. At query time we load all
/// vectors into memory and rank by cosine similarity. This is fast enough for tens of
/// thousands of chunks. For 100k+ chunks, swap to SQL Server 2025 vector columns or
/// a dedicated vector DB like Qdrant.
/// </summary>
public class VectorStoreService(
    KnowledgeDbContext db,
    EmbeddingService embeddingService,
    IOptions<KnowledgeBaseOptions> options,
    ILogger<VectorStoreService> logger)
{
    private readonly KnowledgeBaseOptions _opts = options.Value;

    public async Task UpsertChunksAsync(int documentId, List<(string text, float[] embedding)> chunks)
    {
        // Remove old chunks for this document before re-indexing
        var old = db.Chunks.Where(c => c.DocumentId == documentId);
        db.Chunks.RemoveRange(old);

        for (int i = 0; i < chunks.Count; i++)
        {
            db.Chunks.Add(new DocumentChunk
            {
                DocumentId = documentId,
                ChunkIndex = i,
                Content = chunks[i].text,
                EmbeddingJson = JsonSerializer.Serialize(chunks[i].embedding)
            });
        }

        await db.SaveChangesAsync();
        logger.LogDebug("Upserted {Count} chunks for document {DocId}", chunks.Count, documentId);
    }

    /// <summary>
    /// Find top-K most similar chunks to the query embedding.
    /// </summary>
    public async Task<List<(DocumentChunk chunk, float score)>> SearchAsync(float[] queryEmbedding, int topK)
    {
        // Load all chunks with their document info
        var allChunks = await db.Chunks
            .Include(c => c.Document)
            .Where(c => c.Document != null && c.Document.Status == IndexStatus.Indexed)
            .ToListAsync();

        // Score in memory
        var scored = allChunks
            .Select(chunk =>
            {
                float[] vec;
                try { vec = JsonSerializer.Deserialize<float[]>(chunk.EmbeddingJson) ?? []; }
                catch { vec = []; }
                float score = vec.Length > 0
                    ? EmbeddingService.CosineSimilarity(queryEmbedding, vec)
                    : 0f;
                return (chunk, score);
            })
            .OrderByDescending(x => x.score)
            .Take(topK)
            .ToList();

        return scored;
    }
}
