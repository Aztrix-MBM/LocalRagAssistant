using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using LocalRagAssistant.Models;
using Microsoft.Extensions.Logging;

namespace LocalRagAssistant.Services;

/// <summary>
/// Extracts paragraph text from Word (.docx) files, splitting sections on heading styles.
/// </summary>
public sealed class DocxExtractor : IDocxExtractor
{
    private readonly ILogger<DocxExtractor> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="DocxExtractor"/>.
    /// </summary>
    /// <param name="logger">Logger used for section diagnostics and empty-section warnings.</param>
    public DocxExtractor(ILogger<DocxExtractor> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Reads paragraphs from the document body in order and groups them into sections using heading styles.
    /// If no headings exist, the whole document becomes section 1. Empty sections are logged and skipped.
    /// </summary>
    /// <param name="docxStream">Readable DOCX stream.</param>
    /// <param name="fileName">Source file name used for logs and error messages.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Ordered list of non-empty sections with one-based section order as <c>PageNumber</c>.</returns>
    public async Task<IReadOnlyList<PageText>> ExtractSectionsAsync(
        Stream docxStream,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(docxStream);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("File name must not be empty.", nameof(fileName));
        }

        using var memoryStream = new MemoryStream();
        await docxStream.CopyToAsync(memoryStream, cancellationToken);
        memoryStream.Position = 0;

        WordprocessingDocument document;
        try
        {
            document = WordprocessingDocument.Open(memoryStream, isEditable: false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidOperationException($"File ni open panna mudiyala: {fileName}", ex);
        }

        var sections = new List<PageText>();

        using (document)
        {
            var mainPart = document.MainDocumentPart;
            var body = mainPart?.Document?.Body;
            if (body is null)
            {
                _logger.LogWarning("DOCX '{FileName}' has no document body.", fileName);
                return sections;
            }

            var headingStyleIds = CollectHeadingStyleIds(mainPart!);
            var currentLines = new List<string>();
            bool inHeadingSection = false;
            int sectionCounter = 0;

            foreach (var paragraph in body.Descendants<Paragraph>())
            {
                cancellationToken.ThrowIfCancellationRequested();

                string text = paragraph.InnerText.Trim();
                bool isHeading = IsHeadingParagraph(paragraph, headingStyleIds);

                if (isHeading)
                {
                    if (inHeadingSection || currentLines.Count > 0)
                    {
                        sectionCounter++;
                        FlushSection(sections, currentLines, sectionCounter, fileName);
                        currentLines.Clear();
                    }

                    inHeadingSection = true;
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        currentLines.Add(text);
                    }
                }
                else if (!string.IsNullOrWhiteSpace(text))
                {
                    currentLines.Add(text);
                }
            }

            if (inHeadingSection || currentLines.Count > 0)
            {
                sectionCounter++;
                FlushSection(sections, currentLines, sectionCounter, fileName);
            }

            _logger.LogInformation(
                "Extracted {SectionCount} non-empty section(s) from DOCX '{FileName}'.",
                sections.Count,
                fileName);
        }

        return sections;
    }

    private void FlushSection(
        List<PageText> sections,
        List<string> lines,
        int sectionNumber,
        string fileName)
    {
        if (lines.Count == 0)
        {
            _logger.LogWarning(
                "Section {SectionNumber} of '{FileName}' has no extractable text. Skipping section.",
                sectionNumber,
                fileName);
            return;
        }

        string sectionText = string.Join(Environment.NewLine, lines).Trim();
        if (string.IsNullOrWhiteSpace(sectionText))
        {
            _logger.LogWarning(
                "Section {SectionNumber} of '{FileName}' has no extractable text. Skipping section.",
                sectionNumber,
                fileName);
            return;
        }

        sections.Add(new PageText(sectionNumber, sectionText));
    }

    private static HashSet<string> CollectHeadingStyleIds(MainDocumentPart mainPart)
    {
        var headingIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var styles = mainPart.StyleDefinitionsPart?.Styles;
        if (styles is null)
        {
            return headingIds;
        }

        foreach (var style in styles.Elements<Style>())
        {
            string? styleId = style.StyleId?.Value;
            string? styleName = style.StyleName?.Val?.Value;

            if (!string.IsNullOrWhiteSpace(styleId) &&
                ((styleName is not null && styleName.StartsWith("Heading", StringComparison.OrdinalIgnoreCase)) ||
                 styleId.StartsWith("Heading", StringComparison.OrdinalIgnoreCase)))
            {
                headingIds.Add(styleId);
            }
        }

        return headingIds;
    }

    private static bool IsHeadingParagraph(Paragraph paragraph, HashSet<string> headingStyleIds)
    {
        string? styleId = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value;
        if (string.IsNullOrWhiteSpace(styleId))
        {
            return false;
        }

        return styleId.StartsWith("Heading", StringComparison.OrdinalIgnoreCase) ||
               headingStyleIds.Contains(styleId);
    }
}
