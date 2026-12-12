using LocalRagAssistant.Data;
using LocalRagAssistant.Models;
using LocalRagAssistant.Services;
using Microsoft.Extensions.Options;

namespace LocalRagAssistant.Endpoints;

/// <summary>
/// Maps HTTP API endpoints for document ingestion, listing, and grounded Q&A.
/// </summary>
public static class DocumentEndpoints
{
    /// <summary>
    /// Registers the <c>/api/documents</c> and <c>/api/ask</c> endpoints on the route builder.
    /// </summary>
    /// <param name="app">ASP.NET Core endpoint route builder.</param>
    /// <returns>The updated route builder.</returns>
    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var api = app.MapGroup("/api");

        api.MapGet("/documents", GetDocumentsAsync);
        api.MapPost("/documents", UploadDocumentAsync).DisableAntiforgery();
        api.MapDelete("/documents/{id:long}", DeleteDocumentAsync);
        api.MapPost("/ask", AskQuestionAsync);

        return app;
    }

    private static async Task<IResult> GetDocumentsAsync(
        IDocumentRepository repository,
        CancellationToken cancellationToken)
    {
        var documents = await repository.GetAllDocumentsAsync(cancellationToken);
        var response = documents.Select(d => new DocumentListItemResponse(
            d.Id,
            d.FileName,
            d.UploadedAt,
            d.PageCount));

        return Results.Ok(response);
    }

    private static async Task<IResult> UploadDocumentAsync(
        IFormFile? file,
        IIngestionService ingestionService,
        IOptions<IngestionOptions> ingestionOptions,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return Results.BadRequest(new ApiErrorResponse("Please select a non-empty PDF, TXT, Markdown, PPTX, or DOCX file."));
        }

        var options = ingestionOptions.Value;
        if (file.Length > options.MaxUploadSizeBytes)
        {
            return Results.Json(
                new ApiErrorResponse($"File exceeds the maximum upload size of {options.MaxUploadSizeMb} MB."),
                statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        string extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        bool allowed = options.AllowedExtensions.Any(
            ext => string.Equals(ext, extension, StringComparison.OrdinalIgnoreCase));

        if (!allowed)
        {
            string supported = string.Join(", ", options.AllowedExtensions);
            return Results.BadRequest(
                new ApiErrorResponse($"Unsupported file type '{extension}'. Allowed types: {supported}."));
        }

        try
        {
            await using var stream = file.OpenReadStream();
            var result = await ingestionService.IngestStreamAsync(stream, file.FileName, cancellationToken);

            if (result.DocumentId is null)
            {
                return Results.BadRequest(new ApiErrorResponse(result.Message));
            }

            return Results.Ok(new UploadDocumentResponse(
                result.DocumentId.Value,
                result.FileName,
                result.PageCount,
                result.ChunkCount,
                result.IsDuplicate,
                result.Message));
        }
        catch (OllamaUnavailableException ex)
        {
            return Results.Json(
                new ApiErrorResponse(ex.Message),
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new ApiErrorResponse(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new ApiErrorResponse(ex.Message));
        }
    }

    private static async Task<IResult> DeleteDocumentAsync(
        long id,
        IDocumentRepository repository,
        CancellationToken cancellationToken)
    {
        var deleted = await repository.DeleteDocumentAsync(id, cancellationToken);
        if (deleted is null)
        {
            return Results.NotFound(new ApiErrorResponse($"Document with id {id} was not found."));
        }

        return Results.Ok(deleted);
    }

    private static async Task<IResult> AskQuestionAsync(
        AskRequest? request,
        IQueryService queryService,
        IChatHistoryRepository chatHistoryRepository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Question))
        {
            return Results.BadRequest(new ApiErrorResponse("Question is required."));
        }

        try
        {
            var result = await queryService.AskAsync(request.Question, cancellationToken);

            var sources = result.Sources
                .GroupBy(s => (s.FileName, s.PageNumber))
                .Select(g =>
                {
                    var best = g.OrderByDescending(x => x.FinalScore).First();
                    return new SourceCitation(
                        best.FileName,
                        best.PageNumber,
                        Math.Round(best.Similarity, 4),
                        Math.Round(best.KeywordScore, 4),
                        Math.Round(best.FinalScore, 4));
                })
                .ToList();

            try
            {
                await chatHistoryRepository.SaveMessageAsync(
                    result.Question,
                    result.Answer,
                    sources,
                    result.ChatModelCalled,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                var logger = loggerFactory.CreateLogger("DocumentEndpoints");
                logger.LogWarning(ex, "Failed to save chat history entry; returning answer anyway.");
            }

            return Results.Ok(new AskResponse(
                result.Answer,
                sources,
                result.ChatModelCalled));
        }
        catch (OllamaUnavailableException ex)
        {
            return Results.Json(
                new ApiErrorResponse(ex.Message),
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new ApiErrorResponse(ex.Message));
        }
    }

    private sealed record AskRequest(string? Question);

    private sealed record AskResponse(
        string Answer,
        IReadOnlyList<SourceCitation> Sources,
        bool ChatModelCalled);

    private sealed record UploadDocumentResponse(
        long DocumentId,
        string FileName,
        int PageCount,
        int ChunkCount,
        bool IsDuplicate,
        string Message);

    private sealed record DocumentListItemResponse(
        long Id,
        string FileName,
        string UploadedAt,
        int PageCount);

    private sealed record ApiErrorResponse(string Error);
}
