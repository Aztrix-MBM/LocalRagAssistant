using LocalRagAssistant.Models;

namespace LocalRagAssistant.Services;

/// <summary>
/// Coordinates document hashing, text extraction, chunking, embedding, and persistence.
/// </summary>
public interface IIngestionService
{
    /// <summary>
    /// Ingests a PDF, TXT, or Markdown file from disk if it is not already stored.
    /// </summary>
    /// <param name="filePath">Path to the document file to ingest.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Outcome of the ingestion including duplicate status and produced chunks.</returns>
    Task<IngestionResult> IngestPdfAsync(
        string filePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ingests an uploaded document stream (PDF, TXT, or Markdown) if it is not already stored.
    /// </summary>
    /// <param name="contentStream">Readable stream containing the document bytes.</param>
    /// <param name="fileName">Original file name including extension.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Outcome of the ingestion including duplicate status and chunk count.</returns>
    Task<IngestionResult> IngestStreamAsync(
        Stream contentStream,
        string fileName,
        CancellationToken cancellationToken = default);
}
