namespace LocalRagAssistant.Models;

/// <summary>
/// Configuration settings for connecting to the local Ollama server.
/// </summary>
public sealed class OllamaOptions
{
    public const string SectionName = "Ollama";

    /// <summary>
    /// Base URL of the local Ollama server (for example, http://localhost:11434).
    /// </summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Ollama model name used to generate text embeddings.
    /// </summary>
    public string EmbeddingModel { get; set; } = string.Empty;

    /// <summary>
    /// Ollama model name reserved for chat generation in later milestones.
    /// </summary>
    public string ChatModel { get; set; } = string.Empty;

    /// <summary>
    /// Prefix prepended to document chunks before generating ingestion embeddings.
    /// </summary>
    public string DocumentPrefix { get; set; } = string.Empty;

    /// <summary>
    /// Prefix prepended to user questions before generating query embeddings.
    /// </summary>
    public string QueryPrefix { get; set; } = string.Empty;

    /// <summary>
    /// HTTP request timeout in seconds for Ollama calls.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 120;
}
