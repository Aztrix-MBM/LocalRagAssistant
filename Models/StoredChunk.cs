namespace LocalRagAssistant.Models;

/// <summary>
/// Represents a chunk loaded from SQLite along with its document file name and embedding vector.
/// </summary>
/// <param name="Id">Database identifier of the chunk.</param>
/// <param name="FileName">Source file name from the parent document record.</param>
/// <param name="PageNumber">One-based page number where the chunk originated.</param>
/// <param name="ChunkIndex">Zero-based chunk index within the document.</param>
/// <param name="Text">Chunk text content.</param>
/// <param name="Embedding">Decoded embedding vector.</param>
public sealed record StoredChunk(
    long Id,
    string FileName,
    int PageNumber,
    int ChunkIndex,
    string Text,
    float[] Embedding);
