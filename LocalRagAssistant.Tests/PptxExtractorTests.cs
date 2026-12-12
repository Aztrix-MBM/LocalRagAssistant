using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using LocalRagAssistant.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Drawing = DocumentFormat.OpenXml.Drawing;

namespace LocalRagAssistant.Tests;

public sealed class PptxExtractorTests
{
    private readonly PptxExtractor _extractor = new(NullLogger<PptxExtractor>.Instance);

    [Fact]
    public async Task ExtractSlidesAsync_TwoSlides_ReturnsTwoPageTextsWithSlideNumbers()
    {
        using var stream = BuildPptxStream(
        [
            ["Slide One Title", "Overview of local RAG."],
            ["Slide Two Title", "Cosine similarity and keyword scoring."]
        ]);

        var slides = await _extractor.ExtractSlidesAsync(stream, "deck.pptx");

        Assert.Equal(2, slides.Count);
        Assert.Equal(1, slides[0].PageNumber);
        Assert.Contains("Slide One Title", slides[0].Text);
        Assert.Contains("Overview of local RAG.", slides[0].Text);

        Assert.Equal(2, slides[1].PageNumber);
        Assert.Contains("Slide Two Title", slides[1].Text);
        Assert.Contains("Cosine similarity and keyword scoring.", slides[1].Text);
    }

    [Fact]
    public async Task ExtractSlidesAsync_EmptySlide_SkipsEmptySlide()
    {
        using var stream = BuildPptxStream(
        [
            ["Slide 1 content."],
            [],
            ["Slide 3 content."]
        ]);

        var slides = await _extractor.ExtractSlidesAsync(stream, "with-blank.pptx");

        Assert.Equal(2, slides.Count);
        Assert.Equal(1, slides[0].PageNumber);
        Assert.Equal(3, slides[1].PageNumber);
    }

    [Fact]
    public async Task ExtractSlidesAsync_CorruptFile_ThrowsClearError()
    {
        using var corruptStream = new MemoryStream(Encoding.UTF8.GetBytes("not a valid pptx archive"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _extractor.ExtractSlidesAsync(corruptStream, "broken.pptx"));

        Assert.Equal("File ni open panna mudiyala: broken.pptx", ex.Message);
    }

    private static MemoryStream BuildPptxStream(IReadOnlyList<string[]> slidesLines)
    {
        var ms = new MemoryStream();
        using (var presentationDoc = PresentationDocument.Create(ms, PresentationDocumentType.Presentation, autoSave: true))
        {
            var presentationPart = presentationDoc.AddPresentationPart();
            presentationPart.Presentation = new Presentation(new SlideIdList());
            var slideIdList = presentationPart.Presentation.SlideIdList!;

            uint slideIdCounter = 256;
            for (int i = 0; i < slidesLines.Count; i++)
            {
                var slidePart = presentationPart.AddNewPart<SlidePart>();
                var shapeTree = new ShapeTree(
                    new NonVisualGroupShapeProperties(
                        new NonVisualDrawingProperties { Id = 1U, Name = string.Empty },
                        new NonVisualGroupShapeDrawingProperties(),
                        new ApplicationNonVisualDrawingProperties()),
                    new GroupShapeProperties(new Drawing.TransformGroup()));

                if (slidesLines[i].Length > 0)
                {
                    var textBody = new TextBody(new Drawing.BodyProperties(), new Drawing.ListStyle());
                    foreach (string line in slidesLines[i])
                    {
                        textBody.Append(new Drawing.Paragraph(new Drawing.Run(new Drawing.Text(line))));
                    }

                    shapeTree.Append(new Shape(
                        new NonVisualShapeProperties(
                            new NonVisualDrawingProperties { Id = 2U, Name = "TextBox" },
                            new NonVisualShapeDrawingProperties(new Drawing.ShapeLocks { NoGrouping = true }),
                            new ApplicationNonVisualDrawingProperties()),
                        new ShapeProperties(),
                        textBody));
                }

                slidePart.Slide = new Slide(new CommonSlideData(shapeTree));
                slidePart.Slide.Save();

                string relId = presentationPart.GetIdOfPart(slidePart);
                slideIdList.Append(new SlideId { Id = slideIdCounter++, RelationshipId = relId });
            }

            presentationPart.Presentation.Save();
        }

        ms.Position = 0;
        return ms;
    }
}
