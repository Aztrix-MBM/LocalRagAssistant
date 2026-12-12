using LocalRagAssistant.Models;

namespace LocalRagAssistant.Services;

/// <summary>
/// Splits extracted document pages into overlapping text chunks.
/// </summary>
public interface ITextChunker
{
    /// <summary>
    /// Splits a collection of extracted pages into chunks following configured word-size and overlap rules.
    /// </summary>
    /// <param name="fileName">Source file name associated with the pages.</param>
    /// <param name="pages">Ordered pages of extracted text.</param>
    /// <returns>Ordered list of chunks across all pages.</returns>
    IReadOnlyList<DocumentChunk> ChunkPages(string fileName, IReadOnlyList<PageText> pages);
}
