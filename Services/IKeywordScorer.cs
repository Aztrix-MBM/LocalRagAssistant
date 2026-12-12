namespace LocalRagAssistant.Services;

/// <summary>
/// Computes a normalized keyword overlap score between a user question and chunk text.
/// </summary>
public interface IKeywordScorer
{
    /// <summary>
    /// Computes the fraction of meaningful question keywords present as whole words in the chunk text.
    /// </summary>
    /// <param name="question">User question text.</param>
    /// <param name="chunkText">Document chunk text.</param>
    /// <returns>Score in [0.0, 1.0], or 0.0 when no meaningful keywords exist.</returns>
    double ComputeScore(string question, string chunkText);
}
