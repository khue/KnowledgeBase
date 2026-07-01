using KnowledgeBase.API.Data;
using KnowledgeBase.API.Models;
using KnowledgeBase.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeBase.API.Controllers;

// -------------------------------------------------------------------------
// POST /api/query  — ask a question
// -------------------------------------------------------------------------
[ApiController]
[Route("api/[controller]")]
public class QueryController(QueryService queryService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<QueryResponse>> Ask(
        [FromBody] QueryRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
            return BadRequest("Question is required.");

        var response = await queryService.AskAsync(request, ct);
        return Ok(response);
    }
}

// -------------------------------------------------------------------------
// GET  /api/documents          — list all indexed documents
// GET  /api/documents/stats    — index statistics
// POST /api/documents/reindex  — trigger full re-index
// POST /api/documents/reindex/{id} — re-index a single document
// DELETE /api/documents/{id}   — remove a document from the index
// -------------------------------------------------------------------------
[ApiController]
[Route("api/[controller]")]
public class DocumentsController(
    KnowledgeDbContext db,
    DocumentIndexService indexService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<DocumentDto>>> GetAll()
    {
        var docs = await db.Documents
            .Where(d => d.Status != IndexStatus.Deleted)
            .OrderByDescending(d => d.IndexedAt)
            .Select(d => new DocumentDto(
                d.Id, d.FileName, d.FilePath, d.FileExtension,
                d.FileSizeBytes, d.LastModified, d.IndexedAt,
                d.Status, d.ChunkCount, d.ErrorMessage))
            .ToListAsync();

        return Ok(docs);
    }

    [HttpGet("stats")]
    public async Task<ActionResult<IndexStatsDto>> GetStats()
    {
        var docs = await db.Documents.ToListAsync();
        var stats = new IndexStatsDto(
            TotalDocuments:   docs.Count(d => d.Status != IndexStatus.Deleted),
            IndexedDocuments: docs.Count(d => d.Status == IndexStatus.Indexed),
            PendingDocuments: docs.Count(d => d.Status == IndexStatus.Pending),
            FailedDocuments:  docs.Count(d => d.Status == IndexStatus.Failed),
            TotalChunks:      docs.Sum(d => d.ChunkCount),
            LastIndexedAt:    docs.Where(d => d.IndexedAt != default)
                                  .OrderByDescending(d => d.IndexedAt)
                                  .FirstOrDefault()?.IndexedAt
        );
        return Ok(stats);
    }

    [HttpPost("reindex")]
    public IActionResult ReindexAll()
    {
        // Fire and forget — returns immediately, indexing runs in background
        _ = Task.Run(() => indexService.IndexFolderAsync());
        return Accepted(new { message = "Full re-index started." });
    }

    [HttpPost("reindex/{id:int}")]
    public async Task<IActionResult> ReindexOne(int id)
    {
        var doc = await db.Documents.FindAsync(id);
        if (doc is null) return NotFound();

        _ = Task.Run(() => indexService.IndexFileAsync(doc.FilePath));
        return Accepted(new { message = $"Re-indexing {doc.FileName}." });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var doc = await db.Documents.FindAsync(id);
        if (doc is null) return NotFound();

        doc.Status = IndexStatus.Deleted;
        await db.SaveChangesAsync();
        return NoContent();
    }
}
