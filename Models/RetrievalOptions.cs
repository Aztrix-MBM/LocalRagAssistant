namespace LocalRagAssistant.Models;

/// <summary>
/// Configuration settings for hybrid vector and keyword retrieval.
/// </summary>
public sealed class RetrievalOptions
{
    public const string SectionName = "Retrieval";

    /// <summary>
    /// Maximum number of top-scoring chunks to pass to the chat model.
    /// </summary>
    public int TopK { get; set; } = 5;

    /// <summary>
    /// Minimum final score required for a chunk to be included in context.
    /// </summary>
    public double SimilarityThreshold { get; set; } = 0.3;

    /// <summary>
    /// Weight applied to the keyword match score when computing the hybrid final score.
    /// </summary>
    public double KeywordWeight { get; set; } = 0.15;
}
