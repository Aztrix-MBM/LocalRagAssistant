using LocalRagAssistant.Models;

namespace LocalRagAssistant.Services;

/// <summary>
/// Extracts plain text slide by slide from PowerPoint (.pptx) presentations.
/// </summary>
public interface IPptxExtractor
{
    /// <summary>
    /// Extracts text slide by slide from a readable PPTX stream.
    /// </summary>
    /// <param name="pptxStream">Readable PPTX stream.</param>
    /// <param name="fileName">Source file name used for logs and error messages.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Ordered list of extracted slides with one-based slide numbers.</returns>
    Task<IReadOnlyList<PageText>> ExtractSlidesAsync(
        Stream pptxStream,
        string fileName,
        CancellationToken cancellationToken = default);
}
