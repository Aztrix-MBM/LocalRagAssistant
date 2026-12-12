using LocalRagAssistant.Data;
using LocalRagAssistant.Endpoints;
using LocalRagAssistant.Models;
using LocalRagAssistant.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

var mode = DetectExecutionMode(args);

if (mode == ExecutionMode.Web)
{
    var webBuilder = WebApplication.CreateBuilder(args);
    ConfigureConfiguration(webBuilder.Configuration, args);
    ConfigureApplicationServices(webBuilder.Services, webBuilder.Configuration);

    // Allow slightly more than MaxUploadSizeBytes for multipart headers so endpoint validation returns JSON 413.
    var ingestionConfig = webBuilder.Configuration
        .GetSection(IngestionOptions.SectionName)
        .Get<IngestionOptions>() ?? new IngestionOptions();

    long multipartLimit = ingestionConfig.MaxUploadSizeBytes + (1024L * 1024L);
    webBuilder.Services.Configure<FormOptions>(options =>
    {
        options.MultipartBodyLengthLimit = multipartLimit;
    });
    webBuilder.WebHost.ConfigureKestrel(kestrel =>
    {
        kestrel.Limits.MaxRequestBodySize = multipartLimit;
    });

    var app = webBuilder.Build();

    app.UseExceptionHandler(errorApp =>
    {
        errorApp.Run(async context =>
        {
            var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
            if (exceptionFeature?.Error is BadHttpRequestException badRequest &&
                badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge)
            {
                context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                await context.Response.WriteAsJsonAsync(new
                {
                    error = $"File exceeds the maximum upload size of {ingestionConfig.MaxUploadSizeMb} MB."
                });
                return;
            }

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new
            {
                error = "An unexpected server error occurred."
            });
        });
    });

    var repository = app.Services.GetRequiredService<IDocumentRepository>();
    await repository.InitializeAsync();

    app.UseDefaultFiles();
    app.UseStaticFiles();
    app.MapDocumentEndpoints();
    app.MapChatHistoryEndpoints();

    await app.RunAsync();
    return 0;
}

// Console mode (Milestone 1, 2, and 3 CLI compatibility)
var hostBuilder = Host.CreateApplicationBuilder(args);
ConfigureConfiguration(hostBuilder.Configuration);
ConfigureApplicationServices(hostBuilder.Services, hostBuilder.Configuration);

using IHost host = hostBuilder.Build();

var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Program");
var ingestionOptions = host.Services.GetRequiredService<IOptions<IngestionOptions>>().Value;
var consoleRepository = host.Services.GetRequiredService<IDocumentRepository>();
var ingestionService = host.Services.GetRequiredService<IIngestionService>();
var queryService = host.Services.GetRequiredService<IQueryService>();

try
{
    await consoleRepository.InitializeAsync();

    if (mode == ExecutionMode.Ask)
    {
        string question = string.Join(" ", args.Skip(1)).Trim();
        if (string.IsNullOrWhiteSpace(question))
        {
            logger.LogError("Please provide a question after 'ask'. Example: dotnet run -- ask \"What is sentence-aware chunking?\"");
            return 1;
        }

        var queryResult = await queryService.AskAsync(question);
        PrintQueryResult(queryResult);
        return 0;
    }

    string requestedPath = args[0].Equals("ingest", StringComparison.OrdinalIgnoreCase)
        ? (args.Length > 1 && !string.IsNullOrWhiteSpace(args[1]) ? args[1] : ingestionOptions.InputFilePath)
        : args[0];

    if (string.IsNullOrWhiteSpace(requestedPath))
    {
        logger.LogError("No document path provided. Set Ingestion:InputFilePath in appsettings.json or pass a path argument.");
        return 1;
    }

    string resolvedPath = ResolveInputPath(requestedPath);
    var ingestionResult = await ingestionService.IngestPdfAsync(resolvedPath);

    Console.WriteLine();
    Console.WriteLine(ingestionResult.Message);

    if (!ingestionResult.IsDuplicate && ingestionResult.Chunks.Count > 0)
    {
        Console.WriteLine();
        Console.WriteLine($"=== Ingestion Output: {ingestionResult.FileName} ({ingestionResult.Chunks.Count} chunks) ===");

        foreach (var chunk in ingestionResult.Chunks)
        {
            Console.WriteLine();
            Console.WriteLine($"--- Chunk #{chunk.ChunkIndex} | Page {chunk.PageNumber} | {chunk.WordCount} words ---");
            Console.WriteLine(chunk.Text);
        }
    }

    var stats = await consoleRepository.GetStorageStatsAsync();
    Console.WriteLine();
    Console.WriteLine(
        $"SQLite Storage Summary -> Documents: {stats.DocumentCount}, Chunks: {stats.ChunkCount}, Empty Embedding BLOBs: {stats.EmptyEmbeddingCount}");

    return 0;
}
catch (OllamaUnavailableException ex)
{
    Console.WriteLine();
    Console.WriteLine(ex.Message);
    return 1;
}
catch (FileNotFoundException ex)
{
    logger.LogError(ex, "Input file not found: {FileName}", ex.FileName);
    return 1;
}
catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
{
    logger.LogError(ex, "Operation failed: {Message}", ex.Message);
    return 1;
}
catch (Exception ex)
{
    logger.LogError(ex, "Unexpected application error.");
    return 1;
}

static ExecutionMode DetectExecutionMode(string[] cliArgs)
{
    if (cliArgs.Length == 0)
    {
        return ExecutionMode.Web;
    }

    string first = cliArgs[0];
    if (first.Equals("ask", StringComparison.OrdinalIgnoreCase))
    {
        return ExecutionMode.Ask;
    }

    if (first.Equals("ingest", StringComparison.OrdinalIgnoreCase))
    {
        return ExecutionMode.Ingest;
    }

    // Treat direct file paths (not ASP.NET Core switches like --urls) as console ingestion mode.
    if (!first.StartsWith('-'))
    {
        return ExecutionMode.Ingest;
    }

    return ExecutionMode.Web;
}

static void ConfigureConfiguration(ConfigurationManager configuration, string[]? cliArgs = null)
{
    string basePath = File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json"))
        ? Directory.GetCurrentDirectory()
        : AppContext.BaseDirectory;

    configuration
        .SetBasePath(basePath)
        .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
        .AddEnvironmentVariables();

    if (cliArgs is { Length: > 0 })
    {
        configuration.AddCommandLine(cliArgs);
    }
}

static void ConfigureApplicationServices(IServiceCollection services, IConfiguration configuration)
{
    services
        .AddOptions<IngestionOptions>()
        .Bind(configuration.GetSection(IngestionOptions.SectionName))
        .Validate(
            o => o.TargetChunkWords > 0 &&
                 o.OverlapWords >= 0 &&
                 o.OverlapWords < o.TargetChunkWords &&
                 o.MaxUploadSizeMb > 0 &&
                 o.AllowedExtensions.Length > 0,
            "Ingestion settings in appsettings.json are invalid.")
        .ValidateOnStart();

    services
        .AddOptions<OllamaOptions>()
        .Bind(configuration.GetSection(OllamaOptions.SectionName))
        .Validate(
            o => Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out _) &&
                 !string.IsNullOrWhiteSpace(o.EmbeddingModel) &&
                 !string.IsNullOrWhiteSpace(o.ChatModel) &&
                 o.TimeoutSeconds > 0,
            "Ollama settings in appsettings.json are invalid.")
        .ValidateOnStart();

    services
        .AddOptions<DatabaseOptions>()
        .Bind(configuration.GetSection(DatabaseOptions.SectionName))
        .Validate(
            o => !string.IsNullOrWhiteSpace(o.ConnectionString),
            "Database:ConnectionString in appsettings.json must not be empty.")
        .ValidateOnStart();

    services
        .AddOptions<RetrievalOptions>()
        .Bind(configuration.GetSection(RetrievalOptions.SectionName))
        .Validate(
            o => o.TopK > 0 && o.SimilarityThreshold is >= -1.0 and <= 1.0 && o.KeywordWeight >= 0.0,
            "Retrieval settings in appsettings.json are invalid.")
        .ValidateOnStart();

    services
        .AddOptions<ChatHistoryOptions>()
        .Bind(configuration.GetSection(ChatHistoryOptions.SectionName))
        .Validate(
            o => o.MaxHistoryItems > 0,
            "ChatHistory:MaxHistoryItems in appsettings.json must be greater than zero.")
        .ValidateOnStart();

    services.AddHttpClient<IEmbeddingService, OllamaEmbeddingService>(ConfigureOllamaHttpClient);
    services.AddHttpClient<IChatService, OllamaChatService>(ConfigureOllamaHttpClient);

    services.AddSingleton<SqliteConnectionFactory>();
    services.AddSingleton<IPdfExtractor, PdfPigExtractor>();
    services.AddSingleton<IPptxExtractor, PptxExtractor>();
    services.AddSingleton<IDocxExtractor, DocxExtractor>();
    services.AddSingleton<ITextChunker, SentenceAwareTextChunker>();
    services.AddSingleton<IDocumentRepository, SqliteDocumentRepository>();
    services.AddSingleton<IChatHistoryRepository, SqliteChatHistoryRepository>();
    services.AddSingleton<IIngestionService, IngestionService>();
    services.AddSingleton<ICosineSimilarityCalculator, CosineSimilarityCalculator>();
    services.AddSingleton<IKeywordScorer, KeywordScorer>();
    services.AddSingleton<IQueryService, QueryService>();
}

static void ConfigureOllamaHttpClient(IServiceProvider sp, HttpClient client)
{
    var ollamaOptions = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;
    string normalizedBaseUrl = ollamaOptions.BaseUrl.TrimEnd('/') + "/";
    client.BaseAddress = new Uri(normalizedBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(ollamaOptions.TimeoutSeconds);
}

static void PrintQueryResult(QueryResult result)
{
    Console.WriteLine();
    Console.WriteLine($"Question: {result.Question}");
    Console.WriteLine($"Chat Model Called: {(result.ChatModelCalled ? "Yes" : "No")}");
    Console.WriteLine();
    Console.WriteLine("Answer:");
    Console.WriteLine(result.Answer);
    Console.WriteLine();
    Console.WriteLine("Sources:");

    if (result.Sources.Count == 0)
    {
        Console.WriteLine("  (none)");
        return;
    }

    foreach (var source in result.Sources)
    {
        Console.WriteLine(
            $"  - {source.FileName}, page {source.PageNumber} (chunk #{source.ChunkIndex}, cosine: {source.Similarity:F4}, keyword: {source.KeywordScore:F4}, final: {source.FinalScore:F4})");
    }
}

static string ResolveInputPath(string path)
{
    if (Path.IsPathRooted(path))
    {
        return path;
    }

    string fromWorkingDir = Path.GetFullPath(path, Directory.GetCurrentDirectory());
    if (File.Exists(fromWorkingDir))
    {
        return fromWorkingDir;
    }

    return Path.GetFullPath(path, AppContext.BaseDirectory);
}

internal enum ExecutionMode
{
    Web,
    Ingest,
    Ask
}
