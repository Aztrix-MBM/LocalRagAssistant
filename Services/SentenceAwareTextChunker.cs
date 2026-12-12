using System.Text.RegularExpressions;
using LocalRagAssistant.Models;
using Microsoft.Extensions.Options;

namespace LocalRagAssistant.Services;

/// <summary>
/// Splits page text into chunks of roughly 400 words with 50-word overlap without breaking sentences.
/// </summary>
public sealed partial class SentenceAwareTextChunker : ITextChunker
{
    private const int OvershootToleranceWords = 50;

    private readonly int _targetChunkWords;
    private readonly int _overlapWords;

    /// <summary>
    /// Initializes a new instance of <see cref="SentenceAwareTextChunker"/>.
    /// </summary>
    /// <param name="options">Ingestion configuration controlling chunk size and overlap.</param>
    public SentenceAwareTextChunker(IOptions<IngestionOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var config = options.Value;

        if (config.TargetChunkWords <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "TargetChunkWords must be greater than zero.");
        }

        if (config.OverlapWords < 0 || config.OverlapWords >= config.TargetChunkWords)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "OverlapWords must be non-negative and less than TargetChunkWords.");
        }

        _targetChunkWords = config.TargetChunkWords;
        _overlapWords = config.OverlapWords;
    }

    /// <summary>
    /// Splits extracted pages into sequential chunks while preserving sentence boundaries.
    /// </summary>
    /// <param name="fileName">Source file name associated with the pages.</param>
    /// <param name="pages">Ordered pages of extracted text.</param>
    /// <returns>Ordered list of chunks with page numbers and word counts.</returns>
    public IReadOnlyList<DocumentChunk> ChunkPages(string fileName, IReadOnlyList<PageText> pages)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("File name must not be empty.", nameof(fileName));
        }

        ArgumentNullException.ThrowIfNull(pages);

        var chunks = new List<DocumentChunk>();
        int chunkIndex = 0;

        foreach (var page in pages)
        {
            if (string.IsNullOrWhiteSpace(page.Text))
            {
                continue;
            }

            var sentences = SplitIntoSentences(page.Text);
            if (sentences.Count == 0)
            {
                continue;
            }

            foreach (var chunkText in BuildChunksFromSentences(sentences))
            {
                int wordCount = CountWords(chunkText);
                chunks.Add(new DocumentChunk(fileName, page.PageNumber, chunkIndex++, chunkText, wordCount));
            }
        }

        return chunks;
    }

    private IEnumerable<string> BuildChunksFromSentences(IReadOnlyList<string> sentences)
    {
        int startIndex = 0;

        while (startIndex < sentences.Count)
        {
            int firstSentenceWords = CountWords(sentences[startIndex]);

            // Fallback only when a single sentence by itself exceeds the target chunk limit.
            if (firstSentenceWords > _targetChunkWords)
            {
                foreach (var oversizedPart in SplitOversizedSentence(sentences[startIndex]))
                {
                    yield return oversizedPart;
                }

                startIndex++;
                continue;
            }

            int endIndex = startIndex;
            int currentWords = firstSentenceWords;

            while (endIndex + 1 < sentences.Count)
            {
                int nextWords = CountWords(sentences[endIndex + 1]);
                int combinedWords = currentWords + nextWords;

                if (combinedWords <= _targetChunkWords)
                {
                    endIndex++;
                    currentWords = combinedWords;
                    continue;
                }

                // Allow a small overshoot only if adding the sentence brings the total closer to target.
                int deficitWithoutNext = _targetChunkWords - currentWords;
                int overshootWithNext = combinedWords - _targetChunkWords;
                if (overshootWithNext <= OvershootToleranceWords && overshootWithNext < deficitWithoutNext)
                {
                    endIndex++;
                    currentWords = combinedWords;
                }

                break;
            }

            yield return string.Join(" ", sentences.Skip(startIndex).Take(endIndex - startIndex + 1));

            if (endIndex >= sentences.Count - 1)
            {
                yield break;
            }

            // Walk backwards across whole sentences to carry ~OverlapWords into the next chunk.
            int nextStart = endIndex + 1;
            int carriedWords = 0;

            for (int i = endIndex; i > startIndex; i--)
            {
                int sentenceWords = CountWords(sentences[i]);
                if (carriedWords > 0 && carriedWords + sentenceWords > _overlapWords + OvershootToleranceWords)
                {
                    break;
                }

                carriedWords += sentenceWords;
                nextStart = i;

                if (carriedWords >= _overlapWords)
                {
                    break;
                }
            }

            // Guarantee forward progress even if no whole sentence fits neatly as overlap.
            startIndex = Math.Max(startIndex + 1, nextStart);
        }
    }

    private IEnumerable<string> SplitOversizedSentence(string sentence)
    {
        var words = WhitespaceSplitRegex().Split(sentence.Trim())
            .Where(w => w.Length > 0)
            .ToArray();

        int step = Math.Max(1, _targetChunkWords - _overlapWords);
        for (int i = 0; i < words.Length; i += step)
        {
            int length = Math.Min(_targetChunkWords, words.Length - i);
            yield return string.Join(" ", words, i, length);

            if (i + length >= words.Length)
            {
                yield break;
            }
        }
    }

    private static List<string> SplitIntoSentences(string rawText)
    {
        string normalized = rawText.Replace("\r\n", "\n").Replace('\r', '\n');
        var paragraphs = ParagraphBreakRegex().Split(normalized);
        var sentences = new List<string>();

        foreach (var paragraph in paragraphs)
        {
            string collapsed = WhitespaceCollapseRegex().Replace(paragraph.Trim(), " ");
            if (string.IsNullOrWhiteSpace(collapsed))
            {
                continue;
            }

            foreach (var part in SentenceBoundaryRegex().Split(collapsed))
            {
                string trimmed = part.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed))
                {
                    sentences.Add(trimmed);
                }
            }
        }

        return sentences;
    }

    private static int CountWords(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        int count = 0;
        bool inWord = false;

        foreach (char ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                inWord = false;
            }
            else if (!inWord)
            {
                inWord = true;
                count++;
            }
        }

        return count;
    }

    [GeneratedRegex(@"\n\s*\n+")]
    private static partial Regex ParagraphBreakRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceCollapseRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceSplitRegex();

    [GeneratedRegex(@"(?<=[.!?][""'\)\]]*)\s+(?=[\p{L}\p{N}""'\(\[])")]
    private static partial Regex SentenceBoundaryRegex();
}
