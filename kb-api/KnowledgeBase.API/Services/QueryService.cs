using KnowledgeBase.API.Models;
using Microsoft.Extensions.Options;
using System.Text;
using System.Text.Json;

namespace KnowledgeBase.API.Services;

public class QueryService(
    EmbeddingService embeddingService,
    VectorStoreService vectorStore,
    IHttpClientFactory httpClientFactory,
    IOptions<KnowledgeBaseOptions> options,
    ILogger<QueryService> logger)
{
    private readonly KnowledgeBaseOptions _opts = options.Value;

    public async Task<QueryResponse> AskAsync(QueryRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
            throw new ArgumentException("Question cannot be empty.");

        var topK = request.TopK ?? _opts.TopKResults;

        // 1. Embed the user's question
        logger.LogInformation("Embedding query: {Question}", request.Question);
        var queryEmbedding = await embeddingService.EmbedAsync(request.Question);

        // 2. Retrieve top-K most relevant chunks
        var results = await vectorStore.SearchAsync(queryEmbedding, topK);

        if (!results.Any())
        {
            return new QueryResponse(
                "I couldn't find any relevant information in the knowledge base to answer your question.",
                [],
                0);
        }

        // 3. Build context from retrieved chunks
        var contextBuilder = new StringBuilder();
        contextBuilder.AppendLine("Use the following excerpts from the knowledge base to answer the question.");
        contextBuilder.AppendLine("If the answer is not in the excerpts, say so clearly.");
        contextBuilder.AppendLine("Always cite which document your answer comes from.\n");
        contextBuilder.AppendLine("--- KNOWLEDGE BASE EXCERPTS ---\n");

        var citations = new List<SourceCitation>();

        foreach (var (chunk, score) in results)
        {
            if (chunk.Document is null) continue;

            contextBuilder.AppendLine($"[{chunk.Document.FileName}]");
            contextBuilder.AppendLine(chunk.Content);
            contextBuilder.AppendLine();

            // Avoid duplicate citations for same document
            if (!citations.Any(c => c.DocumentId == chunk.DocumentId))
            {
                citations.Add(new SourceCitation(
                    chunk.DocumentId,
                    chunk.Document.FileName,
                    chunk.Document.FilePath,
                    chunk.Content.Length > 200
                        ? chunk.Content[..200] + "..."
                        : chunk.Content
                ));
            }
        }

        contextBuilder.AppendLine("--- END OF EXCERPTS ---");

        // 4. Call Claude (Anthropic)
        logger.LogInformation("Calling Claude for answer generation");
        var (answer, tokensUsed) = await CallClaudeAsync(
            contextBuilder.ToString(),
            request.Question,
            ct);

        return new QueryResponse(answer, citations, tokensUsed);
    }

    // -------------------------------------------------------------------------
    // Anthropic Claude API call
    // -------------------------------------------------------------------------
    private async Task<(string answer, int tokens)> CallClaudeAsync(
        string context, string question, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient("Anthropic");

        var systemPrompt =
            "You are a helpful knowledge base assistant. " +
            "Answer questions based strictly on the provided knowledge base excerpts. " +
            "Be concise and accurate. Always mention which document(s) your answer is based on. " +
            "If the information is not available in the excerpts, clearly state that.";

        var payload = new
        {
            model      = _opts.ChatModel,    // claude-sonnet-4-20250514
            max_tokens = 1024,
            system     = systemPrompt,
            messages   = new[]
            {
                new
                {
                    role    = "user",
                    content = $"{context}\n\nQuestion: {question}"
                }
            }
        };

        var response = await client.PostAsync(
            "messages",
            new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            ct);

        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);

        var answer = doc.RootElement
            .GetProperty("content")[0]
            .GetProperty("text")
            .GetString() ?? "";

        var tokens = doc.RootElement
            .GetProperty("usage")
            .GetProperty("output_tokens")
            .GetInt32();

        return (answer, tokens);
    }
}
