namespace VectorDbService;

public sealed class VectorItem
{
    public required string Id { get; init; }
    public required string EquipmentName { get; init; }
    public required string Content { get; init; }
    public required float[] Embedding { get; init; }
    public Dictionary<string, object>? Metadata { get; init; }
    public string? SourcePath { get; init; }
}

public sealed class VectorSearchResult
{
    public required string Id { get; init; }
    public required string EquipmentName { get; init; }
    public required string Content { get; init; }
    public double Similarity { get; init; }
    public Dictionary<string, object>? Metadata { get; init; }
    public string? SourcePath { get; init; }
}

public interface IVectorDbService
{
    Task UpsertAsync(IEnumerable<VectorItem> items, CancellationToken ct = default);
    Task<IReadOnlyList<VectorSearchResult>> SearchByEmbeddingAsync(float[] queryEmbedding, int topK = 5, double threshold = 0.0, CancellationToken ct = default);
}

public sealed class SupabaseVectorOptions
{
    public string BaseUrl { get; set; } = string.Empty; // e.g. https://xxx.supabase.co
    public string ApiKey { get; set; } = string.Empty; // service role preferred
    public string Table { get; set; } = "equipment_vectors";
    public string RpcMatchName { get; set; } = "match_equipment";
    public int EmbeddingDimensions { get; set; } = 3072;
    public string Schema { get; set; } = "public";
} 