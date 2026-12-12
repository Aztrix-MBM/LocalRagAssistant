namespace LocalRagAssistant.Services;

/// <summary>
/// Computes cosine similarity between numeric embedding vectors.
/// </summary>
public interface ICosineSimilarityCalculator
{
    /// <summary>
    /// Computes the cosine similarity between two equal-length vectors in the range [-1, 1].
    /// </summary>
    /// <param name="vectorA">First embedding vector.</param>
    /// <param name="vectorB">Second embedding vector.</param>
    /// <returns>Cosine similarity score, or 0 if either vector has zero magnitude.</returns>
    double Compute(ReadOnlySpan<float> vectorA, ReadOnlySpan<float> vectorB);
}
