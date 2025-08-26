using System.ComponentModel;
using System.Text;
using McpDotNet.Server;
using Microsoft.Extensions.DependencyInjection;
using EmbeddingService;
using VectorDbService;

namespace McpServer.Tools;

[McpToolType]
public static class SearchTools
{
    [McpTool, Description("Search BHA equipment properties via vector similarity. Input: query (string), top_k (int, optional). Returns structured equipment texts.")]
    public static async Task<string> search_bha_equipment(string query, int top_k = 5)
    {
        if (ServiceLocator.Provider is null)
        {
            return "Server not initialized.";
        }

        var embedding = ServiceLocator.Provider.GetRequiredService<IEmbeddingService>();
        var vectorDb = ServiceLocator.Provider.GetRequiredService<IVectorDbService>();

        var qvec = await embedding.EmbedAsync(query);
        var hits = await vectorDb.SearchByEmbeddingAsync(qvec, Math.Max(1, top_k), 0.0);

        var sb = new StringBuilder();
        foreach (var h in hits)
        {
            sb.AppendLine($"Equipment: {h.EquipmentName}");
            sb.AppendLine(h.Content.Trim());
            if (!string.IsNullOrWhiteSpace(h.SourcePath))
            {
                sb.AppendLine($"Source: {h.SourcePath}");
            }
            sb.AppendLine($"Similarity: {h.Similarity:F4}");
            sb.AppendLine();
        }

        return sb.ToString().Trim();
    }
} 