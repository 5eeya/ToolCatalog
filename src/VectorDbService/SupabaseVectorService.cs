using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace VectorDbService;

public sealed class SupabaseVectorService : IVectorDbService
{
    private readonly HttpClient httpClient;
    private readonly SupabaseVectorOptions options;

    public SupabaseVectorService(HttpClient httpClient, IOptions<SupabaseVectorOptions> options)
    {
        this.httpClient = httpClient;
        this.options = options.Value;
    }

    public async Task UpsertAsync(IEnumerable<VectorItem> items, CancellationToken ct = default)
    {
        var rows = items.Select(i => new SupabaseUpsertRow
        {
            Id = i.Id,
            EquipmentName = i.EquipmentName,
            Content = i.Content,
            Embedding = i.Embedding,
            Metadata = i.Metadata,
            SourcePath = i.SourcePath
        }).ToArray();

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{options.BaseUrl}/rest/v1/{options.Table}?on_conflict=id");
        req.Headers.Add("apikey", options.ApiKey);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        req.Headers.Add("Prefer", "resolution=merge-duplicates");
        req.Content = JsonContent.Create(rows);

        using var resp = await httpClient.SendAsync(req, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<VectorSearchResult>> SearchByEmbeddingAsync(float[] queryEmbedding, int topK = 5, double threshold = 0.0, CancellationToken ct = default)
    {
        var payload = new SupabaseMatchRequest
        {
            QueryEmbedding = queryEmbedding,
            MatchCount = topK,
            MatchThreshold = threshold
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{options.BaseUrl}/rest/v1/rpc/{options.RpcMatchName}");
        req.Headers.Add("apikey", options.ApiKey);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        req.Content = JsonContent.Create(payload);

        using var resp = await httpClient.SendAsync(req, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();

        var rows = await resp.Content.ReadFromJsonAsync<List<SupabaseMatchRow>>(cancellationToken: ct).ConfigureAwait(false) ?? new();
        return rows.Select(r => new VectorSearchResult
        {
            Id = r.Id,
            EquipmentName = r.EquipmentName,
            Content = r.Content,
            Metadata = r.Metadata,
            SourcePath = r.SourcePath,
            Similarity = r.Similarity
        }).ToList();
    }
} 