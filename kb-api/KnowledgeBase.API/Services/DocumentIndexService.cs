using KnowledgeBase.API.Data;
using KnowledgeBase.API.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text;

namespace KnowledgeBase.API.Services;

public class DocumentIndexService(
    KnowledgeDbContext db,
    TextExtractorService extractor,
    EmbeddingService embeddingService,
    VectorStoreService vectorStore,
    IOptions<KnowledgeBaseOptions> options,
    ILogger<DocumentIndexService> logger)
{
    private readonly KnowledgeBaseOptions _opts = options.Value;

    // -------------------------------------------------------------------------
    // Index a single file — skips if unchanged (same hash)
    // -------------------------------------------------------------------------
    public async Task<IndexedDocument> IndexFileAsync(string filePath, CancellationToken ct = default)
    {
        var fileInfo = new FileInfo(filePath);
        if (!fileInfo.Exists)
            throw new FileNotFoundException("File not found.", filePath);

        var hash = ComputeHash(filePath);

        // Check if already indexed and unchanged
        var existing = await db.Documents
            .FirstOrDefaultAsync(d => d.FilePath == filePath, ct);

        if (existing is not null && existing.FileHash == hash && existing.Status == IndexStatus.Indexed)
        {
            logger.LogDebug("Skipping unchanged file: {File}", filePath);
            return existing;
        }

        // Upsert document record
        var doc = existing ?? new IndexedDocument { FilePath = filePath };
        doc.FileName      = fileInfo.Name;
        doc.FileExtension = fileInfo.Extension.ToLowerInvariant();
        doc.FileSizeBytes = fileInfo.Length;
        doc.FileHash      = hash;
        doc.LastModified  = fileInfo.LastWriteTimeUtc;
        doc.Status        = IndexStatus.Pending;
        doc.ErrorMessage  = null;

        if (existing is null) db.Documents.Add(doc);
        await db.SaveChangesAsync(ct);

        try
        {
            // Extract text
            logger.LogInformation("Extracting text from: {File}", fileInfo.Name);
            var text = await extractor.ExtractAsync(filePath);

            if (string.IsNullOrWhiteSpace(text))
            {
                doc.Status = IndexStatus.Indexed;
                doc.ChunkCount = 0;
                doc.IndexedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                return doc;
            }

            // Chunk the text
            var chunks = ChunkText(text, fileInfo.Name);
            logger.LogInformation("Chunked into {Count} chunks: {File}", chunks.Count, fileInfo.Name);

            // Embed all chunks
            var progress = new Progress<int>(i =>
                logger.LogDebug("Embedding chunk {I}/{Total} for {File}", i, chunks.Count, fileInfo.Name));

            var embeddings = await embeddingService.EmbedBatchAsync(chunks, progress, ct);

            // Store in vector store
            var chunkPairs = chunks.Zip(embeddings, (text, emb) => (text, emb)).ToList();
            await vectorStore.UpsertChunksAsync(doc.Id, chunkPairs);

            doc.Status     = IndexStatus.Indexed;
            doc.ChunkCount = chunks.Count;
            doc.IndexedAt  = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            logger.LogInformation("Indexed: {File} ({Chunks} chunks)", fileInfo.Name, chunks.Count);

            try { File.Delete(filePath); }
            catch (Exception ex) { logger.LogWarning(ex, "Indexed but could not delete source file: {File}", filePath); }

            return doc;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to index: {File}", filePath);
            doc.Status       = IndexStatus.Failed;
            doc.ErrorMessage = ex.Message;
            await db.SaveChangesAsync(ct);
            throw;
        }
    }

    // -------------------------------------------------------------------------
    // Re-index the entire watched folder
    // -------------------------------------------------------------------------
    public async Task IndexFolderAsync(CancellationToken ct = default)
    {
        var files = new List<string>();

        foreach (var path in _opts.WatchedFolderPaths)
        {
            if (!Directory.Exists(path))
            {
                logger.LogWarning("Watched folder does not exist: {Path}", path);
                continue;
            }

            var folderFiles = Directory.EnumerateFiles(path, "*.*", SearchOption.AllDirectories)
                .Where(f => _opts.SupportedExtensions.Contains(
                    Path.GetExtension(f).ToLowerInvariant()));

            files.AddRange(folderFiles);
            logger.LogInformation("Found {Count} files to index in {Path}", files.Count, path);
        }

        // Index each file
        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            try { await IndexFileAsync(file, ct); }
            catch { /* already logged, continue with next file */ }
        }
    }

    // -------------------------------------------------------------------------
    // Remove a document and its chunks
    // -------------------------------------------------------------------------
    public async Task RemoveDocumentAsync(string filePath)
    {
        var doc = await db.Documents.FirstOrDefaultAsync(d => d.FilePath == filePath);
        if (doc is null) return;
        doc.Status = IndexStatus.Deleted;
        await db.SaveChangesAsync();
    }

    // -------------------------------------------------------------------------
    // Text chunking — splits on sentence/paragraph boundaries where possible
    // -------------------------------------------------------------------------
    private List<string> ChunkText(string text, string fileName)
    {
        var chunks   = new List<string>();
        var words    = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var chunk    = new StringBuilder();
        int wordCount = 0;

        // Prepend file name as context to every chunk
        var fileContext = $"[Source: {fileName}]\n";

        foreach (var word in words)
        {
            chunk.Append(word).Append(' ');
            wordCount++;

            if (wordCount >= _opts.ChunkSize)
            {
                chunks.Add(fileContext + chunk.ToString().Trim());
                // Overlap: keep last N words for continuity
                var overlapWords = words
                    .Skip(Math.Max(0, chunks.Count * _opts.ChunkSize - _opts.ChunkOverlap))
                    .Take(_opts.ChunkOverlap)
                    .ToArray();
                chunk.Clear();
                if (overlapWords.Length > 0)
                {
                    chunk.Append(string.Join(' ', overlapWords)).Append(' ');
                    wordCount = overlapWords.Length;
                }
                else
                {
                    wordCount = 0;
                }
            }
        }

        // Remaining text
        if (chunk.Length > 0)
            chunks.Add(fileContext + chunk.ToString().Trim());

        return chunks;
    }

    // -------------------------------------------------------------------------
    // SHA256 hash of file contents for change detection
    // -------------------------------------------------------------------------
    private static string ComputeHash(string filePath)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var bytes = sha.ComputeHash(stream);
        return Convert.ToHexString(bytes);
    }
}
