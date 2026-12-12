using System.Security.Cryptography;
using System.Text;
using LocalRagAssistant.Data;
using LocalRagAssistant.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LocalRagAssistant.Services;

/// <summary>
/// Orchestrates duplicate checking, text extraction (PDF, TXT, MD, PPTX, DOCX), chunking, embedding generation, and SQLite storage.
/// </summary>
public sealed class IngestionService : IIngestionService
{
    private readonly IPdfExtractor _pdfExtractor;
    private readonly IPptxExtractor _pptxExtractor;
    private readonly IDocxExtractor _docxExtractor;
    private readonly ITextChunker _textChunker;
    private readonly IEmbeddingService _embeddingService;
    private readonly IDocumentRepository _repository;
    private readonly IngestionOptions _options;
    private readonly OllamaOptions _ollamaOptions;
    private readonly ILogger<IngestionService> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="IngestionService"/>.
    /// </summary>
    /// <param name="pdfExtractor">Service used to extract text from PDF pages.</param>
    /// <param name="pptxExtractor">Service used to extract text from PPTX slides.</param>
    /// <param name="docxExtractor">Service used to extract text from DOCX sections.</param>
    /// <param name="textChunker">Service used to split extracted pages into overlapping chunks.</param>
    /// <param name="embeddingService">Service used to generate chunk embeddings via Ollama.</param>
    /// <param name="repository">Repository used to persist documents and chunks in SQLite.</param>
    /// <param name="options">Configured ingestion limits and allowed file extensions.</param>
    /// <param name="ollamaOptions">Configured Ollama settings including embedding document prefix.</param>
    /// <param name="logger">Logger for ingestion progress and summary.</param>
    public IngestionService(
        IPdfExtractor pdfExtractor,
        IPptxExtractor pptxExtractor,
        IDocxExtractor docxExtractor,
        ITextChunker textChunker,
        IEmbeddingService embeddingService,
        IDocumentRepository repository,
        IOptions<IngestionOptions> options,
        IOptions<OllamaOptions> ollamaOptions,
        ILogger<IngestionService> logger)
    {
        _pdfExtractor = pdfExtractor ?? throw new ArgumentNullException(nameof(pdfExtractor));
        _pptxExtractor = pptxExtractor ?? throw new ArgumentNullException(nameof(pptxExtractor));
        _docxExtractor = docxExtractor ?? throw new ArgumentNullException(nameof(docxExtractor));
        _textChunker = textChunker ?? throw new ArgumentNullException(nameof(textChunker));
        _embeddingService = embeddingService ?? throw new ArgumentNullException(nameof(embeddingService));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        ArgumentNullException.ThrowIfNull(ollamaOptions);
        _ollamaOptions = ollamaOptions.Value;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Reads a supported document file from disk and runs the ingestion pipeline.
    /// </summary>
    /// <param name="filePath">Path to the document file.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>An <see cref="IngestionResult"/> describing the outcome.</returns>
    public async Task<IngestionResult> IngestPdfAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path must not be empty.", nameof(filePath));
        }

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Document file was not found: '{filePath}'.", filePath);
        }

        await using var fileStream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);

        return await IngestStreamAsync(fileStream, Path.GetFileName(filePath), cancellationToken);
    }

    /// <summary>
    /// Validates, hashes, extracts, chunks, embeds, and saves an uploaded document stream.
    /// </summary>
    /// <param name="contentStream">Stream containing the file content.</param>
    /// <param name="fileName">Original file name with extension.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>An <see cref="IngestionResult"/> describing the outcome.</returns>
    public async Task<IngestionResult> IngestStreamAsync(
        Stream contentStream,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contentStream);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("File name must not be empty.", nameof(fileName));
        }

        string safeFileName = Path.GetFileName(fileName);
        string extension = Path.GetExtension(safeFileName).ToLowerInvariant();
        EnsureAllowedExtension(extension);

        // Buffer into memory once (bounded by MaxUploadSizeBytes) so hashing and extraction share one stream.
        using var bufferedStream = new MemoryStream();
        await CopyBoundedAsync(contentStream, bufferedStream, _options.MaxUploadSizeBytes, cancellationToken);

        if (bufferedStream.Length == 0)
        {
            throw new ArgumentException($"Uploaded file '{safeFileName}' is empty.");
        }

        _logger.LogInformation("Starting ingestion for '{FileName}'.", safeFileName);

        bufferedStream.Position = 0;
        byte[] hashBytes = await SHA256.HashDataAsync(bufferedStream, cancellationToken);
        string contentHash = Convert.ToHexString(hashBytes).ToLowerInvariant();

        var existing = await _repository.GetByHashAsync(contentHash, cancellationToken);
        if (existing is not null)
        {
            string duplicateMessage =
                $"Document '{safeFileName}' already exists (DocumentId={existing.Id}, SHA-256: {contentHash}). Skipping ingestion.";
            _logger.LogInformation("{Message}", duplicateMessage);

            return new IngestionResult(
                existing.Id,
                existing.FileName,
                contentHash,
                existing.PageCount,
                existing.ChunkCount,
                [],
                true,
                duplicateMessage);
        }

        bufferedStream.Position = 0;
        IReadOnlyList<PageText> pages = extension switch
        {
            ".pdf" => await _pdfExtractor.ExtractPagesAsync(bufferedStream, safeFileName, cancellationToken),
            ".pptx" => await _pptxExtractor.ExtractSlidesAsync(bufferedStream, safeFileName, cancellationToken),
            ".docx" => await _docxExtractor.ExtractSectionsAsync(bufferedStream, safeFileName, cancellationToken),
            _ => await ExtractPlainTextAsPageOneAsync(bufferedStream, cancellationToken)
        };

        if (pages.Count == 0)
        {
            string emptyMessage = $"No extractable text was found in '{safeFileName}'.";
            _logger.LogWarning("{Message}", emptyMessage);
            return new IngestionResult(null, safeFileName, contentHash, 0, 0, [], false, emptyMessage);
        }

        var chunks = _textChunker.ChunkPages(safeFileName, pages);
        _logger.LogInformation(
            "Generating embeddings for {ChunkCount} chunk(s) from '{FileName}'.",
            chunks.Count,
            safeFileName);

        var chunksWithEmbeddings = new List<(DocumentChunk Chunk, float[] Embedding)>(chunks.Count);
        foreach (var chunk in chunks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string embeddingInput = string.Concat(_ollamaOptions.DocumentPrefix, chunk.Text);
            float[] embedding = await _embeddingService.GenerateEmbeddingAsync(embeddingInput, cancellationToken);
            chunksWithEmbeddings.Add((chunk, embedding));
        }

        long documentId = await _repository.SaveDocumentWithChunksAsync(
            safeFileName,
            contentHash,
            pages.Count,
            chunksWithEmbeddings,
            cancellationToken);

        string successMessage =
            $"Ingested '{safeFileName}' (DocumentId={documentId}, Pages={pages.Count}, Chunks={chunks.Count}).";
        _logger.LogInformation("{Message}", successMessage);

        return new IngestionResult(
            documentId,
            safeFileName,
            contentHash,
            pages.Count,
            chunks.Count,
            chunks,
            false,
            successMessage);
    }

    private void EnsureAllowedExtension(string extension)
    {
        bool allowed = _options.AllowedExtensions.Any(
            ext => string.Equals(ext, extension, StringComparison.OrdinalIgnoreCase));

        if (!allowed)
        {
            string supported = string.Join(", ", _options.AllowedExtensions);
            throw new ArgumentException(
                $"Unsupported file type '{extension}'. Allowed types: {supported}.");
        }
    }

    private static async Task CopyBoundedAsync(
        Stream source,
        Stream destination,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        long totalRead = 0;

        while (true)
        {
            int read = await source.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            totalRead += read;
            if (totalRead > maxBytes)
            {
                long maxMb = maxBytes / (1024 * 1024);
                throw new InvalidOperationException(
                    $"File exceeds the maximum upload size of {maxMb} MB.");
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
    }

    private static async Task<IReadOnlyList<PageText>> ExtractPlainTextAsPageOneAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(
            stream,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            leaveOpen: true);

        string content = await reader.ReadToEndAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(content))
        {
            return [];
        }

        return [new PageText(1, content.Trim())];
    }
}
