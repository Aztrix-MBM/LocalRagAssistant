using System.Text.Json.Serialization;
using LocalRagAssistant.Models;
using Microsoft.Extensions.Options;

namespace LocalRagAssistant.Services;

/// <summary>
/// Calls the local Ollama <c>/api/embeddings</c> endpoint to generate text embeddings.
/// </summary>
public sealed class OllamaEmbeddingService : IEmbeddingService
{
    private readonly HttpClient _httpClient;
    private readonly OllamaOptions _options;

    /// <summary>
    /// Initializes a new instance of <see cref="OllamaEmbeddingService"/>.
    /// </summary>
    /// <param name="httpClient">Configured HTTP client targeting the Ollama server.</param>
    /// <param name="options">Ollama model and endpoint settings.</param>
    public OllamaEmbeddingService(HttpClient httpClient, IOptions<OllamaOptions> options)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
    }

    /// <summary>
    /// Sends text to Ollama's <c>POST /api/embeddings</c> endpoint and returns the float vector.
    /// </summary>
    /// <param name="text">Text chunk to embed.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Non-empty embedding vector returned by Ollama.</returns>
    public async Task<float[]> GenerateEmbeddingAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Text to embed must not be empty.", nameof(text));
        }

        var payload = new OllamaEmbeddingRequest(_options.EmbeddingModel, text);
        var result = await OllamaHttpHelper.PostJsonAsync<OllamaEmbeddingRequest, OllamaEmbeddingResponse>(
            _httpClient,
            "api/embeddings",
            payload,
            "embeddings",
            cancellationToken);

        if (result.Embedding is not { Length: > 0 })
        {
            throw new InvalidOperationException(
                $"Ollama returned an empty embedding for model '{_options.EmbeddingModel}'.");
        }

        return result.Embedding;
    }

    private sealed record OllamaEmbeddingRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("prompt")] string Prompt);

    private sealed record OllamaEmbeddingResponse(
        [property: JsonPropertyName("embedding")] float[]? Embedding);
}
