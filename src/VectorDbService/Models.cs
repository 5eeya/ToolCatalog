using System.Text.Json.Serialization;

namespace VectorDbService;

internal sealed class SupabaseUpsertRow
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("equipment_name")] public required string EquipmentName { get; init; }
    [JsonPropertyName("content")] public required string Content { get; init; }
    [JsonPropertyName("embedding")] public required float[] Embedding { get; init; }
    [JsonPropertyName("metadata")] public Dictionary<string, object>? Metadata { get; init; }
    [JsonPropertyName("source_path")] public string? SourcePath { get; init; }
}

internal sealed class SupabaseMatchRequest
{
    [JsonPropertyName("query_embedding")] public required float[] QueryEmbedding { get; init; }
    [JsonPropertyName("match_count")] public int MatchCount { get; init; } = 5;
    [JsonPropertyName("match_threshold")] public double MatchThreshold { get; init; } = 0.0;
}

internal sealed class SupabaseMatchRow
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("equipment_name")] public string EquipmentName { get; set; } = string.Empty;
    [JsonPropertyName("content")] public string Content { get; set; } = string.Empty;
    [JsonPropertyName("metadata")] public Dictionary<string, object>? Metadata { get; set; }
    [JsonPropertyName("source_path")] public string? SourcePath { get; set; }
    [JsonPropertyName("similarity")] public double Similarity { get; set; }
} 