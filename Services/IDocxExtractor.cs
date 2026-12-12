using LocalRagAssistant.Models;

namespace LocalRagAssistant.Services;

/// <summary>
/// Extracts plain text section by section from Word (.docx) documents.
/// </summary>
public interface IDocxExtractor
{
    /// <summary>
    /// Extracts paragraph text from a readable DOCX stream, splitting into sections by heading paragraphs.
    /// </summary>
    /// <param name="docxStream">Readable DOCX stream.</param>
    /// <param name="fileName">Source file name used for logs and error messages.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Ordered list of extracted sections with one-based section numbers as <c>PageNumber</c>.</returns>
    Task<IReadOnlyList<PageText>> ExtractSectionsAsync(
        Stream docxStream,
        string fileName,
        CancellationToken cancellationToken = default);
}
