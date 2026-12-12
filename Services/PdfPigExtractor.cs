using LocalRagAssistant.Models;
using Microsoft.Extensions.Logging;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace LocalRagAssistant.Services;

/// <summary>
/// Extracts text page by page from PDF files using PdfPig.
/// </summary>
public sealed class PdfPigExtractor : IPdfExtractor
{
    private readonly ILogger<PdfPigExtractor> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="PdfPigExtractor"/>.
    /// </summary>
    /// <param name="logger">Logger used for diagnostic and skipped-page warnings.</param>
    public PdfPigExtractor(ILogger<PdfPigExtractor> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Reads a PDF file asynchronously and extracts text from each readable page.
    /// </summary>
    /// <param name="filePath">Path to the PDF file.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Ordered list of extracted pages with one-based page numbers.</returns>
    public async Task<IReadOnlyList<PageText>> ExtractPagesAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path must not be empty.", nameof(filePath));
        }

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"PDF file was not found: '{filePath}'.", filePath);
        }

        await using var fileStream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);

        return await ExtractPagesAsync(fileStream, Path.GetFileName(filePath), cancellationToken);
    }

    /// <summary>
    /// Extracts text page by page from a PDF stream.
    /// Pages with no extractable text (such as scanned images) are logged and skipped.
    /// </summary>
    /// <param name="pdfStream">Readable PDF stream.</param>
    /// <param name="fileName">Source file name for logging.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Ordered list of extracted pages with one-based page numbers.</returns>
    public async Task<IReadOnlyList<PageText>> ExtractPagesAsync(
        Stream pdfStream,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pdfStream);

        using var memoryStream = new MemoryStream();
        await pdfStream.CopyToAsync(memoryStream, cancellationToken);
        memoryStream.Position = 0;

        var pages = new List<PageText>();

        PdfDocument document;
        try
        {
            document = PdfDocument.Open(memoryStream);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidOperationException(
                $"The PDF file '{fileName}' is invalid, corrupted, or password-protected.",
                ex);
        }

        using (document)
        {
            _logger.LogInformation(
                "Opened PDF '{FileName}' with {PageCount} page(s).",
                fileName,
                document.NumberOfPages);

            for (int pageNumber = 1; pageNumber <= document.NumberOfPages; pageNumber++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var page = document.GetPage(pageNumber);

                // ContentOrderTextExtractor preserves reading order and word spacing better than raw page.Text.
                string text = ContentOrderTextExtractor.GetText(page);
                if (string.IsNullOrWhiteSpace(text))
                {
                    text = page.Text;
                }

                if (string.IsNullOrWhiteSpace(text))
                {
                    _logger.LogWarning(
                        "Page {PageNumber} of '{FileName}' has no extractable text (possibly scanned). Skipping page.",
                        pageNumber,
                        fileName);
                    continue;
                }

                pages.Add(new PageText(pageNumber, text.Trim()));
            }
        }

        return pages;
    }
}
