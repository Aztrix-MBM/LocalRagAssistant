namespace LocalRagAssistant.Models;

/// <summary>
/// Represents extracted text content from a single page of a document.
/// </summary>
/// <param name="PageNumber">One-based page number in the source document.</param>
/// <param name="Text">Extracted plain text from the page.</param>
public sealed record PageText(int PageNumber, string Text);
