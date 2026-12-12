using System.Text.Json.Serialization;
using LocalRagAssistant.Models;
using Microsoft.Extensions.Options;

namespace LocalRagAssistant.Services;

/// <summary>
/// Calls the local Ollama <c>/api/chat</c> endpoint with streaming disabled.
/// </summary>
public sealed class OllamaChatService : IChatService
{
    private readonly HttpClient _httpClient;
    private readonly OllamaOptions _options;

    /// <summary>
    /// Initializes a new instance of <see cref="OllamaChatService"/>.
    /// </summary>
    /// <param name="httpClient">Configured HTTP client targeting the Ollama server.</param>
    /// <param name="options">Ollama model and endpoint settings.</param>
    public OllamaChatService(HttpClient httpClient, IOptions<OllamaOptions> options)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
    }

    /// <summary>
    /// Calls <c>POST /api/chat</c> with <c>stream: false</c> and returns the assistant message.
    /// </summary>
    /// <param name="systemPrompt">System grounding prompt.</param>
    /// <param name="userPrompt">Context blocks and user question.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Non-empty assistant answer.</returns>
    public async Task<string> GenerateAnswerAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(systemPrompt))
        {
            throw new ArgumentException("System prompt must not be empty.", nameof(systemPrompt));
        }

        if (string.IsNullOrWhiteSpace(userPrompt))
        {
            throw new ArgumentException("User prompt must not be empty.", nameof(userPrompt));
        }

        var payload = new OllamaChatRequest(
            _options.ChatModel,
            Stream: false,
            Messages:
            [
                new OllamaChatMessage("system", systemPrompt),
                new OllamaChatMessage("user", userPrompt)
            ]);

        var result = await OllamaHttpHelper.PostJsonAsync<OllamaChatRequest, OllamaChatResponse>(
            _httpClient,
            "api/chat",
            payload,
            "chat",
            cancellationToken);

        string? content = result.Message?.Content;
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException(
                $"Ollama returned an empty chat response for model '{_options.ChatModel}'.");
        }

        return content.Trim();
    }

    private sealed record OllamaChatRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("stream")] bool Stream,
        [property: JsonPropertyName("messages")] IReadOnlyList<OllamaChatMessage> Messages);

    private sealed record OllamaChatMessage(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string Content);

    private sealed record OllamaChatResponse(
        [property: JsonPropertyName("message")] OllamaChatMessage? Message);
}
