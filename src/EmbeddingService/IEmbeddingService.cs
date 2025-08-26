namespace EmbeddingService;

public interface IEmbeddingService
{
    Task<float[]> EmbedAsync(string text, CancellationToken ct = default);
}

public sealed class EmbeddingOptions
{
    public string Provider { get; set; } = "openai"; // openai | local
    public string ApiKey { get; set; } = string.Empty;
    public string Endpoint { get; set; } = "https://api.openai.com/v1/embeddings";
    public string Model { get; set; } = "text-embedding-3-large"; // 3072 dims
} 