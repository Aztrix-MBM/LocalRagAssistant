using LocalRagAssistant.Data;
using LocalRagAssistant.Models;
using Microsoft.Extensions.Options;

namespace LocalRagAssistant.Endpoints;

/// <summary>
/// Maps HTTP API endpoints for reading and clearing persistent chat history.
/// </summary>
public static class ChatHistoryEndpoints
{
    /// <summary>
    /// Registers <c>GET /api/chat/history</c> and <c>DELETE /api/chat/history</c>.
    /// </summary>
    /// <param name="app">ASP.NET Core endpoint route builder.</param>
    /// <returns>The updated route builder.</returns>
    public static IEndpointRouteBuilder MapChatHistoryEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var group = app.MapGroup("/api/chat");

        group.MapGet("/history", GetHistoryAsync);
        group.MapDelete("/history", ClearHistoryAsync);

        return app;
    }

    private static async Task<IResult> GetHistoryAsync(
        IChatHistoryRepository chatHistoryRepository,
        IOptions<ChatHistoryOptions> options,
        CancellationToken cancellationToken)
    {
        var items = await chatHistoryRepository.GetRecentMessagesAsync(
            options.Value.MaxHistoryItems,
            cancellationToken);

        return Results.Ok(items);
    }

    private static async Task<IResult> ClearHistoryAsync(
        IChatHistoryRepository chatHistoryRepository,
        CancellationToken cancellationToken)
    {
        int deletedCount = await chatHistoryRepository.ClearHistoryAsync(cancellationToken);
        return Results.Ok(new ClearHistoryResponse(deletedCount, "Chat history cleared."));
    }

    private sealed record ClearHistoryResponse(int DeletedCount, string Message);
}
