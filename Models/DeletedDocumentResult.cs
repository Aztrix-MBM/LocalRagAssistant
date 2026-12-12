namespace LocalRagAssistant.Models;

/// <summary>
/// Represents the result of deleting a document and its cascaded chunks.
/// </summary>
/// <param name="DeletedDocumentId">Database identifier of the deleted document.</param>
/// <param name="FileName">Original file name of the deleted document.</param>
/// <param name="DeletedChunks">Number of chunks deleted alongside the document.</param>
public sealed record DeletedDocumentResult(
    long DeletedDocumentId,
    string FileName,
    int DeletedChunks);
