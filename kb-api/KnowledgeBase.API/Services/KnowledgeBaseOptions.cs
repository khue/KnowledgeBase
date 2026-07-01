namespace KnowledgeBase.API.Services;

public class KnowledgeBaseOptions
{
    /// <summary>UNC or local paths to watched folders, e.g. \\server\share\knowledgebase</summary>
    public string[] WatchedFolderPaths { get; set; } = [];

    /// <summary>File extensions to index (e.g. .txt, .md, .pdf, .docx)</summary>
    public string[] SupportedExtensions { get; set; } = [".txt", ".md", ".pdf", ".docx"];

    /// <summary>Approximate token size of each chunk</summary>
    public int ChunkSize { get; set; } = 500;

    /// <summary>Overlap between chunks in tokens</summary>
    public int ChunkOverlap { get; set; } = 50;

    /// <summary>Top-N chunks to retrieve per query</summary>
    public int TopKResults { get; set; } = 5;

    /// <summary>Which LLM provider to use for answer generation: "openai" or "anthropic"</summary>
    public string LlmProvider { get; set; } = "anthropic";

    /// <summary>Which embedding model to use (always OpenAI for now)</summary>
    public string EmbeddingModel { get; set; } = "text-embedding-3-small";

    /// <summary>Which chat model for generation</summary>
    public string ChatModel { get; set; } = "claude-sonnet-4-20250514";
}
