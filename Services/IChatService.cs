namespace LocalRagAssistant.Services;

/// <summary>
/// Generates grounded natural-language answers using a local chat model.
/// </summary>
public interface IChatService
{
    /// <summary>
    /// Sends system instructions and a user prompt to the chat model asynchronously.
    /// </summary>
    /// <param name="systemPrompt">System grounding rules.</param>
    /// <param name="userPrompt">Formatted context and user question.</param>
    /// <param name="cancellationToken">Cancellation token for the async HTTP call.</param>
    /// <returns>Assistant response text.</returns>
    Task<string> GenerateAnswerAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default);
}
