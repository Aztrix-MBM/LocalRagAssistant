using System.Text;
using LocalRagAssistant.Data;
using LocalRagAssistant.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LocalRagAssistant.Services;

/// <summary>
/// Implements RAG retrieval (embed question -> cosine similarity -> top-K threshold) and grounded generation.
/// </summary>
public sealed class QueryService : IQueryService
{
    private const string NotFoundAnswer = "Ithu documents-la illai.";

    private const string SystemInstruction =
        "Answer only from the context below. If the answer is not in the context, " +
        "reply: \"Ithu documents-la illai.\" Always mention the source file and page. " +
        "Reply in the same language as the user's question (Tamil or English).";

    private readonly IEmbeddingService _embeddingService;
    private readonly IDocumentRepository _repository;
    private readonly ICosineSimilarityCalculator _similarityCalculator;
    private readonly IKeywordScorer _keywordScorer;
    private readonly IChatService _chatService;
    private readonly RetrievalOptions _retrievalOptions;
    private readonly OllamaOptions _ollamaOptions;
    private readonly ILogger<QueryService> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="QueryService"/>.
    /// </summary>
    /// <param name="embeddingService">Service used to embed the user question.</param>
    /// <param name="repository">Repository used to load stored chunk embeddings.</param>
    /// <param name="similarityCalculator">Calculator used for brute-force cosine similarity.</param>
    /// <param name="keywordScorer">Scorer used to compute whole-word keyword overlap.</param>
    /// <param name="chatService">Service used to generate the final grounded answer.</param>
    /// <param name="retrievalOptions">Configured top-K, threshold, and keyword weight values.</param>
    /// <param name="ollamaOptions">Configured Ollama settings including embedding query prefix.</param>
    /// <param name="logger">Logger for retrieval diagnostics.</param>
    public QueryService(
        IEmbeddingService embeddingService,
        IDocumentRepository repository,
        ICosineSimilarityCalculator similarityCalculator,
        IKeywordScorer keywordScorer,
        IChatService chatService,
        IOptions<RetrievalOptions> retrievalOptions,
        IOptions<OllamaOptions> ollamaOptions,
        ILogger<QueryService> logger)
    {
        _embeddingService = embeddingService ?? throw new ArgumentNullException(nameof(embeddingService));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _similarityCalculator = similarityCalculator ?? throw new ArgumentNullException(nameof(similarityCalculator));
        _keywordScorer = keywordScorer ?? throw new ArgumentNullException(nameof(keywordScorer));
        _chatService = chatService ?? throw new ArgumentNullException(nameof(chatService));
        ArgumentNullException.ThrowIfNull(retrievalOptions);
        _retrievalOptions = retrievalOptions.Value;
        ArgumentNullException.ThrowIfNull(ollamaOptions);
        _ollamaOptions = ollamaOptions.Value;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Embeds the question, ranks stored chunks by cosine similarity, and generates a cited answer.
    /// Returns "Ithu documents-la illai." without calling the chat model if no chunk meets the threshold.
    /// </summary>
    /// <param name="question">User question in English or Tamil.</param>
    /// <param name="cancellationToken">Cancellation token for the async operation.</param>
    /// <returns>Query outcome containing the answer, matching sources, and whether chat was called.</returns>
    public async Task<QueryResult> AskAsync(
        string question,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            throw new ArgumentException("Question must not be empty.", nameof(question));
        }

        string trimmedQuestion = question.Trim();
        _logger.LogInformation("Processing question: '{Question}'.", trimmedQuestion);

        string embeddingInput = string.Concat(_ollamaOptions.QueryPrefix, trimmedQuestion);
        float[] questionEmbedding = await _embeddingService.GenerateEmbeddingAsync(
            embeddingInput,
            cancellationToken);

        var storedChunks = await _repository.GetAllChunksWithEmbeddingsAsync(cancellationToken);
        if (storedChunks.Count == 0)
        {
            _logger.LogInformation("No chunks found in SQLite. Skipping chat model call.");
            return new QueryResult(trimmedQuestion, NotFoundAnswer, [], ChatModelCalled: false);
        }

        var ranked = storedChunks
            .Select(chunk =>
            {
                double cosine = _similarityCalculator.Compute(questionEmbedding, chunk.Embedding);
                double keywordScore = _keywordScorer.ComputeScore(trimmedQuestion, chunk.Text);
                double finalScore = cosine + (_retrievalOptions.KeywordWeight * keywordScore);

                return new RetrievedChunk(
                    chunk.FileName,
                    chunk.PageNumber,
                    chunk.ChunkIndex,
                    chunk.Text,
                    cosine,
                    keywordScore,
                    finalScore);
            })
            .ToList();

        double bestFinalScore = ranked.Max(c => c.FinalScore);
        double bestCosineScore = ranked.Max(c => c.Similarity);
        var topChunks = ranked
            .Where(c => c.FinalScore >= _retrievalOptions.SimilarityThreshold)
            .OrderByDescending(c => c.FinalScore)
            .Take(_retrievalOptions.TopK)
            .ToList();

        if (topChunks.Count == 0)
        {
            _logger.LogInformation(
                "No chunks met SimilarityThreshold ({Threshold:F2}; best final score: {BestFinal:F4}, best cosine: {BestCosine:F4}). Skipping chat model call.",
                _retrievalOptions.SimilarityThreshold,
                bestFinalScore,
                bestCosineScore);

            return new QueryResult(trimmedQuestion, NotFoundAnswer, [], ChatModelCalled: false);
        }

        _logger.LogInformation(
            "Selected {Count} chunk(s) above threshold {Threshold:F2} (top final score: {TopScore:F4}). Calling chat model.",
            topChunks.Count,
            _retrievalOptions.SimilarityThreshold,
            topChunks[0].FinalScore);

        foreach (var chunk in topChunks)
        {
            _logger.LogInformation(
                "Selected chunk: {FileName} page {PageNumber} (chunk #{ChunkIndex}) -> cosine: {Cosine:F4}, keyword: {KeywordScore:F4}, final: {FinalScore:F4}.",
                chunk.FileName,
                chunk.PageNumber,
                chunk.ChunkIndex,
                chunk.Similarity,
                chunk.KeywordScore,
                chunk.FinalScore);
        }

        string userPrompt = BuildUserPrompt(topChunks, trimmedQuestion);
        string answer = await _chatService.GenerateAnswerAsync(
            SystemInstruction,
            userPrompt,
            cancellationToken);

        return new QueryResult(trimmedQuestion, answer, topChunks, ChatModelCalled: true);
    }

    private static string BuildUserPrompt(
        IReadOnlyList<RetrievedChunk> chunks,
        string question)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Context:");

        foreach (var chunk in chunks)
        {
            sb.AppendLine($"[Source: {chunk.FileName}, page {chunk.PageNumber}]");
            sb.AppendLine(chunk.Text);
            sb.AppendLine();
        }

        sb.Append($"Question: {question}");
        return sb.ToString();
    }
}
