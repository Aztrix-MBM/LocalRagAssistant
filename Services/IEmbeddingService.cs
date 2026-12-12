namespace LocalRagAssistant.Services;

/// <summary>
/// Generates dense vector embeddings for text chunks using a local embedding model.
/// </summary>
public interface IEmbeddingService
{
    /// <summary>
    /// Generates an embedding vector for the supplied text asynchronously.
    /// </summary>
    /// <param name="text">Text to embed.</param>
    /// <param name="cancellationToken">Cancellation token for the async HTTP call.</param>
    /// <returns>Embedding vector as a float array.</returns>
    Task<float[]> GenerateEmbeddingAsync(
        string text,
        CancellationToken cancellationToken = default);
}
