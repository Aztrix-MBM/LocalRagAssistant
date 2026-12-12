namespace LocalRagAssistant.Models;

/// <summary>
/// Represents metadata for an ingested document stored in SQLite.
/// </summary>
/// <param name="Id">Database identifier of the document.</param>
/// <param name="FileName">Original file name.</param>
/// <param name="UploadedAt">UTC timestamp in ISO-8601 format when the document was ingested.</param>
/// <param name="PageCount">Number of readable pages extracted from the document.</param>
/// <param name="ChunkCount">Total chunks stored for this document.</param>
public sealed record DocumentSummary(
    long Id,
    string FileName,
    string UploadedAt,
    int PageCount,
    int ChunkCount);
