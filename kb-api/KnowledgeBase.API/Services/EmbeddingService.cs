using Microsoft.Extensions.Options;
using System.Text;
using System.Text.Json;

namespace KnowledgeBase.API.Services;

/// <summary>
/// Generates embeddings via a local Ollama instance.
/// Make sure Ollama is running: https://ollama.com
/// Pull the model first: ollama pull nomic-embed-text
/// </summary>
public class EmbeddingService(
    IHttpClientFactory httpClientFactory,
    IOptions<KnowledgeBaseOptions> options,
    ILogger<EmbeddingService> logger)
{
    private readonly KnowledgeBaseOptions _opts = options.Value;

    /// <summary>Get embedding vector for a single string.</summary>
    public async Task<float[]> EmbedAsync(string text)
    {
        var client = httpClientFactory.CreateClient("Ollama");

        var payload = new
        {
            model = _opts.EmbeddingModel,   // "nomic-embed-text"
            prompt = text
        };

        var response = await client.PostAsync(
            "api/embeddings",
            new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);

        var embedding = doc.RootElement
            .GetProperty("embedding")
            .EnumerateArray()
            .Select(e => e.GetSingle())
            .ToArray();

        logger.LogDebug("Embedded text ({Chars} chars) → {Dims}-dim vector", text.Length, embedding.Length);
        return embedding;
    }

    /// <summary>
    /// Embed multiple texts sequentially.
    /// Ollama's /api/embeddings is single-input only, so we batch with a small delay
    /// to avoid overwhelming a local instance.
    /// </summary>
    public async Task<List<float[]>> EmbedBatchAsync(
        IEnumerable<string> texts,
        IProgress<int>? progress = null,
        CancellationToken ct = default)
    {
        var list = texts.ToList();
        var results = new List<float[]>(list.Count);

        for (int i = 0; i < list.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            results.Add(await EmbedAsync(list[i]));
            progress?.Report(i + 1);

            // Small courtesy delay so local GPU/CPU isn't pinned at 100%
            if (i < list.Count - 1)
                await Task.Delay(10, ct);
        }

        return results;
    }

    /// <summary>Cosine similarity between two vectors.</summary>
    public static float CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length)
            throw new ArgumentException("Vectors must be the same length.");

        float dot = 0, magA = 0, magB = 0;
        for (int i = 0; i < a.Length; i++)
        {
            dot  += a[i] * b[i];
            magA += a[i] * a[i];
            magB += b[i] * b[i];
        }
        return dot / (MathF.Sqrt(magA) * MathF.Sqrt(magB) + 1e-10f);
    }
}
