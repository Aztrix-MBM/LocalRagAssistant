namespace LocalRagAssistant.Models;

/// <summary>
/// Represents a single chunk of text produced from a document page.
/// </summary>
/// <param name="FileName">Source file name without directory path.</param>
/// <param name="PageNumber">One-based page number where the chunk originated.</param>
/// <param name="ChunkIndex">Zero-based sequential index of the chunk within the document.</param>
/// <param name="Text">Chunk text content.</param>
/// <param name="WordCount">Number of words in the chunk.</param>
public sealed record DocumentChunk(
    string FileName,
    int PageNumber,
    int ChunkIndex,
    string Text,
    int WordCount);
