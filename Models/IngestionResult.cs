namespace LocalRagAssistant.Models;

/// <summary>
/// Represents the outcome of ingesting a document into storage.
/// </summary>
/// <param name="DocumentId">Database identifier of the stored document, or null if skipped or empty.</param>
/// <param name="FileName">Source file name without directory path.</param>
/// <param name="ContentHash">Lowercase SHA-256 hex digest of the source file.</param>
/// <param name="PageCount">Number of readable pages extracted from the document.</param>
/// <param name="ChunkCount">Total chunks stored for this document.</param>
/// <param name="Chunks">Chunks produced during ingestion (empty if skipped as duplicate).</param>
/// <param name="IsDuplicate">True if a document with the same ContentHash already existed.</param>
/// <param name="Message">Human-readable summary of the ingestion outcome.</param>
public sealed record IngestionResult(
    long? DocumentId,
    string FileName,
    string ContentHash,
    int PageCount,
    int ChunkCount,
    IReadOnlyList<DocumentChunk> Chunks,
    bool IsDuplicate,
    string Message);
