namespace LocalRagAssistant.Models;

/// <summary>
/// Represents a persisted question-and-answer entry loaded from SQLite chat history.
/// </summary>
/// <param name="Id">Database identifier of the chat message.</param>
/// <param name="Question">User question text.</param>
/// <param name="Answer">Generated answer text.</param>
/// <param name="Sources">Deserialized source citations associated with the answer.</param>
/// <param name="ChatModelCalled">True if the local chat model was invoked for this entry.</param>
/// <param name="CreatedAt">UTC timestamp in ISO-8601 format when the message was stored.</param>
public sealed record ChatHistoryItem(
    long Id,
    string Question,
    string Answer,
    IReadOnlyList<SourceCitation> Sources,
    bool ChatModelCalled,
    string CreatedAt);
