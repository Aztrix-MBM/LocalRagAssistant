using LocalRagAssistant.Services;

namespace LocalRagAssistant.Tests;

public sealed class KeywordScorerTests
{
    private readonly KeywordScorer _scorer = new();

    [Fact]
    public void ComputeScore_BothKeywordsPresent_ReturnsOne()
    {
        const string chunk = "Database normalization reduces data redundancy across relational tables.";

        double score = _scorer.ComputeScore("Database Normalization", chunk);

        Assert.Equal(1.0, score, precision: 6);
    }

    [Fact]
    public void ComputeScore_NeitherKeywordPresent_ReturnsZero()
    {
        const string chunk = "Vector embeddings represent semantic meaning in high-dimensional space.";

        double score = _scorer.ComputeScore("Database Normalization", chunk);

        Assert.Equal(0.0, score, precision: 6);
    }

    [Fact]
    public void ComputeScore_StopWordsOnly_ReturnsZero()
    {
        const string chunk = "What is the purpose of this guide and how does it work?";

        double score = _scorer.ComputeScore("what is enna", chunk);

        Assert.Equal(0.0, score, precision: 6);
    }

    [Fact]
    public void ComputeScore_StopWordsIgnoredInMixedQuestion_MatchesOnlyMeaningfulKeywords()
    {
        const string chunk = "Relational database normalization eliminates update anomalies.";

        double score = _scorer.ComputeScore("what is Database Normalization enna", chunk);

        Assert.Equal(1.0, score, precision: 6);
    }

    [Fact]
    public void ComputeScore_EmptyQuestion_ReturnsZero()
    {
        const string chunk = "Any sample text in the document.";

        Assert.Equal(0.0, _scorer.ComputeScore(string.Empty, chunk), precision: 6);
        Assert.Equal(0.0, _scorer.ComputeScore("   ", chunk), precision: 6);
    }

    [Fact]
    public void ComputeScore_CaseInsensitiveAndWholeWordMatch_WorksCorrectly()
    {
        const string matchingChunk = "Proper DATABASE design uses third normal form for NORMALIZATION.";
        const string partialSubstringChunk = "The catalog describes educational content.";

        Assert.Equal(1.0, _scorer.ComputeScore("database NORMALIZATION", matchingChunk), precision: 6);
        Assert.Equal(0.0, _scorer.ComputeScore("cat", partialSubstringChunk), precision: 6);
    }
}
