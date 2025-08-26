using System.Security.Cryptography;
using System.Text;
using EmbeddingService;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VectorDbService;
using XmlParser;
using Microsoft.Extensions.Configuration;

namespace McpServer.Indexing;

public sealed class IndexBuilder : BackgroundService
{
    private readonly ILogger<IndexBuilder> logger;
    private readonly IEmbeddingService embedding;
    private readonly IVectorDbService vectorDb;
    private readonly XmlEquipmentParser parser;
    private readonly IOptionsMonitor<EmbeddingOptions> embeddingOptions;
    private readonly IOptionsMonitor<SupabaseVectorOptions> vectorOptions;
    private readonly IConfiguration configuration;

    private FileSystemWatcher? watcher;
    private readonly SemaphoreSlim rebuildLock = new(1, 1);
    private readonly TimeSpan debounce;
    private DateTime lastEvent = DateTime.MinValue;

    public IndexBuilder(
        ILogger<IndexBuilder> logger,
        IEmbeddingService embedding,
        IVectorDbService vectorDb,
        XmlEquipmentParser parser,
        IOptionsMonitor<EmbeddingOptions> embeddingOptions,
        IOptionsMonitor<SupabaseVectorOptions> vectorOptions,
        IConfiguration configuration)
    {
        this.logger = logger;
        this.embedding = embedding;
        this.vectorDb = vectorDb;
        this.parser = parser;
        this.embeddingOptions = embeddingOptions;
        this.vectorOptions = vectorOptions;
        this.configuration = configuration;

        var debounceMs = configuration.GetSection("Indexing").GetValue<int?>("DebounceMs") ?? 500;
        debounce = TimeSpan.FromMilliseconds(debounceMs);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var dataDir = configuration.GetValue<string>("DataDirectory") ?? "data/xml-samples";
        Directory.CreateDirectory(dataDir);

        logger.LogInformation("Initial indexing from {DataDirectory}", dataDir);
        await RebuildAsync(dataDir, stoppingToken);

        var watch = configuration.GetSection("Indexing").GetValue<bool?>("Watch") ?? true;
        if (watch)
        {
            watcher = new FileSystemWatcher(dataDir, "*.xml")
            {
                IncludeSubdirectories = true,
                EnableRaisingEvents = true
            };
            watcher.Created += OnChanged;
            watcher.Changed += OnChanged;
            watcher.Renamed += OnRenamed;
            watcher.Deleted += OnChanged;
            logger.LogInformation("Watching {DataDirectory} for XML changes", dataDir);
        }
    }

    private void OnChanged(object sender, FileSystemEventArgs e)
    {
        lastEvent = DateTime.UtcNow;
        _ = DebouncedRebuildAsync();
    }

    private void OnRenamed(object sender, RenamedEventArgs e)
    {
        lastEvent = DateTime.UtcNow;
        _ = DebouncedRebuildAsync();
    }

    private async Task DebouncedRebuildAsync()
    {
        await Task.Delay(debounce);
        // if more events happened recently, wait a bit longer
        if ((DateTime.UtcNow - lastEvent) < debounce)
        {
            await Task.Delay(debounce);
        }

        var dataDir = configuration.GetValue<string>("DataDirectory") ?? "data/xml-samples";
        await RebuildAsync(dataDir, CancellationToken.None);
    }

    private async Task RebuildAsync(string dataDir, CancellationToken ct)
    {
        if (!await rebuildLock.WaitAsync(0, ct))
        {
            return;
        }
        try
        {
            var xmlFiles = Directory.EnumerateFiles(dataDir, "*.xml", SearchOption.AllDirectories).ToArray();
            var allItems = new List<VectorItem>();

            foreach (var file in xmlFiles)
            {
                try
                {
                    var equipment = parser.ParseFile(file);
                    foreach (var eq in equipment)
                    {
                        var content = parser.FormatStructuredText(eq);
                        var emb = await embedding.EmbedAsync(content, ct);

                        allItems.Add(new VectorItem
                        {
                            Id = eq.Id,
                            EquipmentName = eq.Name,
                            Content = content,
                            Embedding = emb,
                            Metadata = new Dictionary<string, object>
                            {
                                ["propertiesCount"] = eq.Properties.Count
                            },
                            SourcePath = eq.SourcePath
                        });
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to index file {File}", file);
                }
            }

            if (allItems.Count > 0)
            {
                logger.LogInformation("Upserting {Count} vector rows", allItems.Count);
                await vectorDb.UpsertAsync(allItems, ct);
            }
            else
            {
                logger.LogInformation("No equipment parsed. Skipping upsert.");
            }
        }
        finally
        {
            rebuildLock.Release();
        }
    }
} 