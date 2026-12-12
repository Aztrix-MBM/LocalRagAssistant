using System.Text;
using LocalRagAssistant.Models;
using LocalRagAssistant.Services;
using Microsoft.Extensions.Options;

namespace LocalRagAssistant.Tests;

public sealed class SentenceAwareTextChunkerTests
{
    private static SentenceAwareTextChunker CreateChunker(int targetWords = 400, int overlapWords = 50)
    {
        var options = Options.Create(new IngestionOptions
        {
            TargetChunkWords = targetWords,
            OverlapWords = overlapWords
        });

        return new SentenceAwareTextChunker(options);
    }

    [Fact]
    public void ChunkPages_LongPage_ProducesChunksAroundTargetWordCount()
    {
        var chunker = CreateChunker();
        string longPage = BuildNumberedSentences(sentenceCount: 55, wordsPerSentence: 18);

        var chunks = chunker.ChunkPages("sample.pdf", [new PageText(1, longPage)]);

        Assert.True(chunks.Count >= 2);
        for (int i = 0; i < chunks.Count - 1; i++)
        {
            Assert.InRange(chunks[i].WordCount, 350, 450);
        }
    }

    [Fact]
    public void ChunkPages_LongPage_PreservesFiftyWordOverlap()
    {
        var chunker = CreateChunker();
        string longPage = BuildNumberedSentences(sentenceCount: 45, wordsPerSentence: 16);

        var chunks = chunker.ChunkPages("sample.pdf", [new PageText(1, longPage)]);

        Assert.True(chunks.Count >= 2);
        var firstWords = chunks[0].Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var secondWords = chunks[1].Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        int overlapCount = CountExactBoundaryOverlap(firstWords, secondWords);
        Assert.True(overlapCount >= 50, $"Expected at least 50 overlapping words, got {overlapCount}.");
    }

    [Fact]
    public void ChunkPages_NormalSentences_NeverSplitsInsideASentence()
    {
        var chunker = CreateChunker();
        string text = BuildNumberedSentences(sentenceCount: 50, wordsPerSentence: 17);

        var chunks = chunker.ChunkPages("notes.pdf", [new PageText(2, text)]);

        Assert.True(chunks.Count >= 2);
        foreach (var chunk in chunks)
        {
            Assert.StartsWith("Sentence ", chunk.Text);
            Assert.True(
                chunk.Text.EndsWith('.') || chunk.Text.EndsWith('!') || chunk.Text.EndsWith('?'),
                $"Chunk ended mid-sentence: {chunk.Text[^Math.Min(40, chunk.Text.Length)..]}");
        }
    }

    [Fact]
    public void ChunkPages_OversizedSingleSentence_SplitsByWordBoundaries()
    {
        var chunker = CreateChunker();
        string oversized = string.Join(" ", Enumerable.Range(1, 900).Select(i => $"token{i}"));

        var chunks = chunker.ChunkPages("runon.pdf", [new PageText(1, oversized)]);

        Assert.Equal(3, chunks.Count);
        Assert.Equal(400, chunks[0].WordCount);
        Assert.Equal(400, chunks[1].WordCount);
        Assert.Equal(200, chunks[2].WordCount);

        var firstWords = chunks[0].Text.Split(' ');
        var secondWords = chunks[1].Text.Split(' ');
        Assert.Equal(50, CountExactBoundaryOverlap(firstWords, secondWords));
    }

    [Fact]
    public void ChunkPages_EmptyOrWhitespaceInput_ReturnsEmptyList()
    {
        var chunker = CreateChunker();

        var fromEmptyPages = chunker.ChunkPages("empty.pdf", []);
        var fromWhitespacePage = chunker.ChunkPages("blank.pdf", [new PageText(1, "   \r\n\t  ")]);

        Assert.Empty(fromEmptyPages);
        Assert.Empty(fromWhitespacePage);
    }

    [Fact]
    public void ChunkPages_SingleShortSentence_ReturnsSingleChunkWithExactWordCount()
    {
        var chunker = CreateChunker();
        const string shortSentence = "Local RAG keeps private study documents completely offline on your own machine.";

        var chunks = chunker.ChunkPages("short.pdf", [new PageText(4, shortSentence)]);

        var chunk = Assert.Single(chunks);
        Assert.Equal("short.pdf", chunk.FileName);
        Assert.Equal(4, chunk.PageNumber);
        Assert.Equal(0, chunk.ChunkIndex);
        Assert.Equal(12, chunk.WordCount);
        Assert.Equal(shortSentence, chunk.Text);
    }

    [Fact]
    public void ChunkPages_TamilText_CountsWordsAndPreservesSentenceBoundaries()
    {
        var chunker = CreateChunker();
        string[] tamilSentences =
        [
            "தமிழ் உலகின் மிகப் பழமையான செம்மொழிகளில் ஒன்றாகும்.",
            "உள்ளூர் கணினியில் ஆவணங்களைப் பாதுகாப்பாகத் தேடுவது மிகவும் பயனுள்ளதாக இருக்கும்.",
            "மாணவர்கள் தங்கள் குறிப்புகளை விரைவாகப் படித்துப் புரிந்துகொள்ள இது உதவுகிறது.",
            "ஒவ்வொரு பதிலும் எந்தப் பக்கத்தில் இருந்து வந்தது என்பதைத் தெளிவாகக் காட்டுகிறது."
        ];

        var sb = new StringBuilder();
        for (int i = 0; i < 65; i++)
        {
            sb.Append(tamilSentences[i % tamilSentences.Length]).Append(' ');
        }

        string tamilPage = sb.ToString().Trim();
        var chunks = chunker.ChunkPages("tamil-notes.pdf", [new PageText(1, tamilPage)]);

        Assert.True(chunks.Count >= 2);
        foreach (var chunk in chunks)
        {
            int expectedWords = chunk.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
            Assert.Equal(expectedWords, chunk.WordCount);
            Assert.EndsWith(".", chunk.Text);
        }

        Assert.InRange(chunks[0].WordCount, 350, 450);
    }

    private static string BuildNumberedSentences(int sentenceCount, int wordsPerSentence)
    {
        var sb = new StringBuilder();
        for (int s = 1; s <= sentenceCount; s++)
        {
            sb.Append($"Sentence {s}");
            for (int w = 3; w <= wordsPerSentence; w++)
            {
                sb.Append($" word{w}");
            }

            char punctuation = (s % 3) switch
            {
                0 => '?',
                2 => '!',
                _ => '.'
            };
            sb.Append(punctuation).Append(' ');
        }

        return sb.ToString().Trim();
    }

    private static int CountExactBoundaryOverlap(string[] previousWords, string[] nextWords)
    {
        int maxPossible = Math.Min(previousWords.Length, nextWords.Length);
        for (int overlap = maxPossible; overlap >= 1; overlap--)
        {
            bool match = true;
            for (int i = 0; i < overlap; i++)
            {
                if (!string.Equals(
                        previousWords[previousWords.Length - overlap + i],
                        nextWords[i],
                        StringComparison.Ordinal))
                {
                    match = false;
                    break;
                }
            }

            if (match)
            {
                return overlap;
            }
        }

        return 0;
    }
}
