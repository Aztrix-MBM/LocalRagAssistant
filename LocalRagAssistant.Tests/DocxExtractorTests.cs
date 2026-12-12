using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using LocalRagAssistant.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace LocalRagAssistant.Tests;

public sealed class DocxExtractorTests
{
    private readonly DocxExtractor _extractor = new(NullLogger<DocxExtractor>.Instance);

    [Fact]
    public async Task ExtractSectionsAsync_TwoHeadings_ReturnsTwoSections()
    {
        using var stream = BuildDocxStream(
        [
            ("Heading1", "1. Overview"),
            (null, "Local-first RAG keeps documents private."),
            ("Heading2", "2. Storage"),
            (null, "Chunks and vectors live in SQLite.")
        ]);

        var sections = await _extractor.ExtractSectionsAsync(stream, "guide.docx");

        Assert.Equal(2, sections.Count);
        Assert.Equal(1, sections[0].PageNumber);
        Assert.Contains("1. Overview", sections[0].Text);
        Assert.Contains("Local-first RAG keeps documents private.", sections[0].Text);

        Assert.Equal(2, sections[1].PageNumber);
        Assert.Contains("2. Storage", sections[1].Text);
        Assert.Contains("Chunks and vectors live in SQLite.", sections[1].Text);
    }

    [Fact]
    public async Task ExtractSectionsAsync_WithoutHeadings_ReturnsSingleSectionPageOne()
    {
        using var stream = BuildDocxStream(
        [
            (null, "First normal paragraph."),
            (null, "Second normal paragraph.")
        ]);

        var sections = await _extractor.ExtractSectionsAsync(stream, "plain.docx");

        var section = Assert.Single(sections);
        Assert.Equal(1, section.PageNumber);
        Assert.Contains("First normal paragraph.", section.Text);
        Assert.Contains("Second normal paragraph.", section.Text);
    }

    [Fact]
    public async Task ExtractSectionsAsync_CorruptFile_ThrowsClearError()
    {
        using var corruptStream = new MemoryStream(Encoding.UTF8.GetBytes("not a valid docx archive"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _extractor.ExtractSectionsAsync(corruptStream, "broken.docx"));

        Assert.Equal("File ni open panna mudiyala: broken.docx", ex.Message);
    }

    private static MemoryStream BuildDocxStream(IReadOnlyList<(string? StyleId, string Text)> paragraphs)
    {
        var ms = new MemoryStream();
        using (var wordDoc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document, autoSave: true))
        {
            var mainPart = wordDoc.AddMainDocumentPart();
            var body = new Body();

            foreach (var (styleId, text) in paragraphs)
            {
                var p = new Paragraph();
                if (!string.IsNullOrWhiteSpace(styleId))
                {
                    p.ParagraphProperties = new ParagraphProperties(
                        new ParagraphStyleId { Val = styleId });
                }

                p.Append(new Run(new Text(text)));
                body.Append(p);
            }

            mainPart.Document = new Document(body);
            mainPart.Document.Save();
        }

        ms.Position = 0;
        return ms;
    }
}
