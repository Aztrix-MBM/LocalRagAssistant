namespace LocalRagAssistant.Services;

/// <summary>
/// Exception thrown when the local Ollama server cannot be reached.
/// </summary>
public sealed class OllamaUnavailableException : Exception
{
    /// <summary>
    /// Initializes a new instance of <see cref="OllamaUnavailableException"/>.
    /// </summary>
    /// <param name="message">User-friendly error message.</param>
    /// <param name="innerException">Underlying network or timeout exception.</param>
    public OllamaUnavailableException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
