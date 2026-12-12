namespace LocalRagAssistant.Models;

/// <summary>
/// Represents a retrieved chunk paired with its cosine, keyword, and hybrid final scores for a query.
/// </summary>
/// <param name="FileName">Source file name.</param>
/// <param name="PageNumber">One-based page number.</param>
/// <param name="ChunkIndex">Zero-based chunk index.</param>
/// <param name="Text">Chunk text content.</param>
/// <param name="Similarity">Cosine similarity score between query and chunk embeddings.</param>
/// <param name="KeywordScore">Normalized keyword match ratio in [0.0, 1.0].</param>
/// <param name="FinalScore">Combined hybrid score (cosine + KeywordWeight * keywordScore).</param>
public sealed record RetrievedChunk(
    string FileName,
    int PageNumber,
    int ChunkIndex,
    string Text,
    double Similarity,
    double KeywordScore = 0.0,
    double FinalScore = 0.0);
