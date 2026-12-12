using LocalRagAssistant.Models;

namespace LocalRagAssistant.Services;

/// <summary>
/// Extracts plain text page by page from PDF documents.
/// </summary>
public interface IPdfExtractor
{
    /// <summary>
    /// Reads a PDF file asynchronously and extracts text from each non-empty page.
    /// </summary>
    /// <param name="filePath">Path to the PDF file.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Ordered list of extracted pages with one-based page numbers.</returns>
    Task<IReadOnlyList<PageText>> ExtractPagesAsync(
        string filePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Extracts text page by page from a readable PDF stream.
    /// </summary>
    /// <param name="pdfStream">Seekable or readable PDF stream.</param>
    /// <param name="fileName">Source file name used for warning and info logs.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Ordered list of extracted pages with one-based page numbers.</returns>
    Task<IReadOnlyList<PageText>> ExtractPagesAsync(
        Stream pdfStream,
        string fileName,
        CancellationToken cancellationToken = default);
}
