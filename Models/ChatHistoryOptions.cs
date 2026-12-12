namespace LocalRagAssistant.Models;

/// <summary>
/// Configuration settings for persistent chat history.
/// </summary>
public sealed class ChatHistoryOptions
{
    public const string SectionName = "ChatHistory";

    /// <summary>
    /// Maximum number of recent chat messages returned by the history endpoint.
    /// </summary>
    public int MaxHistoryItems { get; set; } = 50;
}
