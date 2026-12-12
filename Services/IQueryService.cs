using LocalRagAssistant.Models;

namespace LocalRagAssistant.Services;

/// <summary>
/// Answers user questions using vector retrieval and a grounded local chat model.
/// </summary>
public interface IQueryService
{
    /// <summary>
    /// Searches stored chunks for context relevant to the question and generates a cited answer.
    /// </summary>
    /// <param name="question">User question in English or Tamil.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Answer along with retrieved source chunks and chat-model invocation status.</returns>
    Task<QueryResult> AskAsync(
        string question,
        CancellationToken cancellationToken = default);
}
