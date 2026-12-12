namespace LocalRagAssistant.Models;

/// <summary>
/// Represents the final answer and supporting sources for a user question.
/// </summary>
/// <param name="Question">Original user question.</param>
/// <param name="Answer">Generated answer or fallback message when no context matches.</param>
/// <param name="Sources">Ranked chunks passed to the chat model.</param>
/// <param name="ChatModelCalled">True if the chat model was invoked; false if skipped due to no matching context.</param>
public sealed record QueryResult(
    string Question,
    string Answer,
    IReadOnlyList<RetrievedChunk> Sources,
    bool ChatModelCalled);
