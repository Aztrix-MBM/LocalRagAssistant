using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using LocalRagAssistant.Models;
using Microsoft.Extensions.Logging;
using Drawing = DocumentFormat.OpenXml.Drawing;

namespace LocalRagAssistant.Services;

/// <summary>
/// Extracts text slide by slide from PowerPoint (.pptx) files using DocumentFormat.OpenXml.
/// </summary>
public sealed class PptxExtractor : IPptxExtractor
{
    private readonly ILogger<PptxExtractor> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="PptxExtractor"/>.
    /// </summary>
    /// <param name="logger">Logger used for slide count diagnostics and empty-slide warnings.</param>
    public PptxExtractor(ILogger<PptxExtractor> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Reads all text runs (<c>a:t</c>) from each slide in presentation order using async stream I/O.
    /// Empty slides are logged as warnings and skipped.
    /// </summary>
    /// <param name="pptxStream">Readable PPTX stream.</param>
    /// <param name="fileName">Source file name used for logs and error messages.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Ordered list of slides with one-based slide numbers.</returns>
    public async Task<IReadOnlyList<PageText>> ExtractSlidesAsync(
        Stream pptxStream,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pptxStream);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("File name must not be empty.", nameof(fileName));
        }

        using var memoryStream = new MemoryStream();
        await pptxStream.CopyToAsync(memoryStream, cancellationToken);
        memoryStream.Position = 0;

        PresentationDocument presentation;
        try
        {
            presentation = PresentationDocument.Open(memoryStream, isEditable: false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidOperationException($"File ni open panna mudiyala: {fileName}", ex);
        }

        var slides = new List<PageText>();

        using (presentation)
        {
            var presentationPart = presentation.PresentationPart;
            var slideIds = presentationPart?.Presentation?.SlideIdList?.Elements<SlideId>().ToList() ?? [];

            _logger.LogInformation(
                "Opened PPTX '{FileName}' with {SlideCount} slide(s).",
                fileName,
                slideIds.Count);

            for (int index = 0; index < slideIds.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int slideNumber = index + 1;
                string? relId = slideIds[index].RelationshipId?.Value;
                if (string.IsNullOrWhiteSpace(relId) ||
                    presentationPart?.GetPartById(relId) is not SlidePart slidePart)
                {
                    _logger.LogWarning(
                        "Slide {SlideNumber} of '{FileName}' could not be resolved. Skipping slide.",
                        slideNumber,
                        fileName);
                    continue;
                }

                string slideText = ExtractSlideText(slidePart);
                if (string.IsNullOrWhiteSpace(slideText))
                {
                    _logger.LogWarning(
                        "Slide {SlideNumber} of '{FileName}' has no extractable text. Skipping slide.",
                        slideNumber,
                        fileName);
                    continue;
                }

                slides.Add(new PageText(slideNumber, slideText));
            }
        }

        return slides;
    }

    private static string ExtractSlideText(SlidePart slidePart)
    {
        if (slidePart.Slide is null)
        {
            return string.Empty;
        }

        // Group Drawing.Text (a:t) runs by Drawing.Paragraph (a:p) so adjacent shapes/bullets keep spacing.
        var paragraphTexts = new List<string>();
        foreach (var paragraph in slidePart.Slide.Descendants<Drawing.Paragraph>())
        {
            string line = string.Concat(paragraph.Descendants<Drawing.Text>().Select(t => t.Text)).Trim();
            if (!string.IsNullOrWhiteSpace(line))
            {
                paragraphTexts.Add(line);
            }
        }

        if (paragraphTexts.Count > 0)
        {
            return string.Join(Environment.NewLine, paragraphTexts);
        }

        // Fallback if a:t nodes appear outside a:p elements.
        return string.Join(
            " ",
            slidePart.Slide.Descendants<Drawing.Text>()
                .Select(t => t.Text.Trim())
                .Where(t => !string.IsNullOrWhiteSpace(t)));
    }
}
