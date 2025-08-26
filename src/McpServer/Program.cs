using McpDotNet;
using McpDotNet.Server;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using EmbeddingService;
using VectorDbService;
using XmlParser;

namespace McpServer;

public static class ServiceLocator
{
    public static IServiceProvider? Provider { get; set; }
}

public sealed class Program
{
    public static async Task Main(string[] args)
    {
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);

        builder.Configuration
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: true, reloadOnChange: true)
            .AddEnvironmentVariables();

        // Options
        builder.Services.Configure<EmbeddingOptions>(builder.Configuration.GetSection("Embedding"));
        builder.Services.Configure<SupabaseVectorOptions>(builder.Configuration.GetSection("Supabase"));

        // Http and services
        builder.Services.AddHttpClient();

        // Embedding provider selection
        builder.Services.AddSingleton<IEmbeddingService>(sp =>
        {
            var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmbeddingOptions>>().Value;
            var http = sp.GetRequiredService<HttpClient>();
            var monitor = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmbeddingOptions>>();
            return opts.Provider?.ToLowerInvariant() switch
            {
                "deepseek" => new DeepSeekEmbeddingService(http, monitor),
                _ => new OpenAiEmbeddingService(http, monitor)
            };
        });

        builder.Services.AddSingleton<IVectorDbService, SupabaseVectorService>();
        builder.Services.AddSingleton<XmlEquipmentParser>();

        // Index builder background service
        builder.Services.AddHostedService<Indexing.IndexBuilder>();

        // MCP Server (stdio) + attribute based tools
        builder.Services
            .AddMcpServer()
            .WithStdioServerTransport()
            .WithTools();

        var host = builder.Build();

        ServiceLocator.Provider = host.Services;
        await host.RunAsync();
    }
} 