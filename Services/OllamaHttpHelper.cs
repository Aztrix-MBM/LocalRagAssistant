using System.Net;
using System.Net.Http.Json;

namespace LocalRagAssistant.Services;

/// <summary>
/// Shared helper for calling local Ollama HTTP endpoints with consistent offline error handling.
/// </summary>
internal static class OllamaHttpHelper
{
    public const string OfflineMessage = "Ollama-ah start pannunga.";

    /// <summary>
    /// Posts a JSON payload to an Ollama endpoint and deserializes the JSON response,
    /// translating connection/timeout/gateway failures into <see cref="OllamaUnavailableException"/>.
    /// </summary>
    public static async Task<TResponse> PostJsonAsync<TRequest, TResponse>(
        HttpClient httpClient,
        string relativePath,
        TRequest payload,
        string operationName,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await httpClient.PostAsJsonAsync(relativePath, payload, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new OllamaUnavailableException(OfflineMessage, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new OllamaUnavailableException(OfflineMessage, ex);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable)
            {
                throw new OllamaUnavailableException(OfflineMessage);
            }

            if (!response.IsSuccessStatusCode)
            {
                string errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new InvalidOperationException(
                    $"Ollama {operationName} request failed ({(int)response.StatusCode} {response.ReasonPhrase}): {errorBody}");
            }

            var result = await response.Content.ReadFromJsonAsync<TResponse>(cancellationToken);
            if (result is null)
            {
                throw new InvalidOperationException(
                    $"Ollama {operationName} returned an empty JSON response.");
            }

            return result;
        }
    }
}
