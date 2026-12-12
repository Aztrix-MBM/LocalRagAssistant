namespace LocalRagAssistant.Models;

/// <summary>
/// Represents a source citation returned with an answer and persisted in chat history.
/// </summary>
/// <param name="FileName">Source file name.</param>
/// <param name="PageNumber">One-based page number.</param>
/// <param name="CosineScore">Raw cosine similarity score.</param>
/// <param name="KeywordScore">Normalized keyword match score.</param>
/// <param name="FinalScore">Combined hybrid retrieval score.</param>
public sealed record SourceCitation(
    string FileName,
    int PageNumber,
    double CosineScore,
    double KeywordScore,
    double FinalScore);
