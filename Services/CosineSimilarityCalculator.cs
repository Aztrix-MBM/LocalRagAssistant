namespace LocalRagAssistant.Services;

/// <summary>
/// Brute-force cosine similarity calculator for dense float embedding vectors.
/// </summary>
public sealed class CosineSimilarityCalculator : ICosineSimilarityCalculator
{
    /// <summary>
    /// Computes the cosine similarity between two equal-length vectors.
    /// </summary>
    /// <param name="vectorA">First embedding vector.</param>
    /// <param name="vectorB">Second embedding vector.</param>
    /// <returns>Cosine similarity score in [-1, 1], or 0 when either vector has zero norm.</returns>
    public double Compute(ReadOnlySpan<float> vectorA, ReadOnlySpan<float> vectorB)
    {
        if (vectorA.IsEmpty || vectorB.IsEmpty)
        {
            throw new ArgumentException("Vectors must not be empty.");
        }

        if (vectorA.Length != vectorB.Length)
        {
            throw new ArgumentException(
                $"Vector dimensions must match ({vectorA.Length} vs {vectorB.Length}).");
        }

        double dotProduct = 0.0;
        double normA = 0.0;
        double normB = 0.0;

        for (int i = 0; i < vectorA.Length; i++)
        {
            double a = vectorA[i];
            double b = vectorB[i];
            dotProduct += a * b;
            normA += a * a;
            normB += b * b;
        }

        if (normA == 0.0 || normB == 0.0)
        {
            return 0.0;
        }

        return dotProduct / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }
}
