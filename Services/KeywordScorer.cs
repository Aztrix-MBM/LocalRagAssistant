using System.Text.RegularExpressions;

namespace LocalRagAssistant.Services;

/// <summary>
/// Extracts non-stopword keywords from a question and computes whole-word match ratios against chunk text.
/// </summary>
public sealed partial class KeywordScorer : IKeywordScorer
{
    private const int MinKeywordLength = 3;

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "is", "the", "a", "an", "of", "what", "which", "who", "how",
        "in", "on", "for", "to", "and", "or",
        "enna", "ethu", "yaar", "epdi", "eppadi"
    };

    /// <summary>
    /// Extracts keywords from <paramref name="question"/> (lowercased, stop words and short tokens removed)
    /// and returns the fraction of those keywords appearing as whole words in <paramref name="chunkText"/>.
    /// </summary>
    /// <param name="question">User question text.</param>
    /// <param name="chunkText">Document chunk text.</param>
    /// <returns>Match ratio in [0.0, 1.0], or 0.0 if the question yields no keywords.</returns>
    public double ComputeScore(string question, string chunkText)
    {
        if (string.IsNullOrWhiteSpace(question) || string.IsNullOrWhiteSpace(chunkText))
        {
            return 0.0;
        }

        var keywords = ExtractKeywords(question);
        if (keywords.Count == 0)
        {
            return 0.0;
        }

        var chunkTokens = TokenizeToSet(chunkText);
        int matched = 0;

        foreach (string keyword in keywords)
        {
            if (chunkTokens.Contains(keyword))
            {
                matched++;
            }
        }

        return (double)matched / keywords.Count;
    }

    private static List<string> ExtractKeywords(string question)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var keywords = new List<string>();

        foreach (string token in NonLetterSplitRegex().Split(question.ToLowerInvariant()))
        {
            if (token.Length < MinKeywordLength || StopWords.Contains(token))
            {
                continue;
            }

            if (seen.Add(token))
            {
                keywords.Add(token);
            }
        }

        return keywords;
    }

    private static HashSet<string> TokenizeToSet(string text)
    {
        var tokens = new HashSet<string>(StringComparer.Ordinal);

        foreach (string token in NonLetterSplitRegex().Split(text.ToLowerInvariant()))
        {
            if (token.Length > 0)
            {
                tokens.Add(token);
            }
        }

        return tokens;
    }

    // Include Unicode combining marks (\p{M}) so Tamil/Indic words are not split across vowel signs.
    [GeneratedRegex(@"[^\p{L}\p{M}]+")]
    private static partial Regex NonLetterSplitRegex();
}
