using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace EmbeddingService;

public sealed class OpenAiEmbeddingService : IEmbeddingService
{
    private readonly HttpClient httpClient;
    private readonly EmbeddingOptions options;

    public OpenAiEmbeddingService(HttpClient httpClient, IOptions<EmbeddingOptions> options)
    {
        this.httpClient = httpClient;
        this.options = options.Value;
    }

    public async Task<float[]> EmbedAsync(string text, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, options.Endpoint);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        req.Content = JsonContent.Create(new
        {
            input = text,
            model = options.Model
        });

        using var resp = await httpClient.SendAsync(req, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();

        using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var result = await JsonSerializer.DeserializeAsync<OpenAiEmbeddingResponse>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }, ct).ConfigureAwait(false);

        var vector = result?.Data?.FirstOrDefault()?.Embedding;
        if (vector is null)
        {
            throw new InvalidOperationException("Embedding API returned no data");
        }

        return vector;
    }

    private sealed class OpenAiEmbeddingResponse
    {
        public List<EmbeddingData> Data { get; set; } = new();
    }

    private sealed class EmbeddingData
    {
        public float[] Embedding { get; set; } = Array.Empty<float>();
    }
} 