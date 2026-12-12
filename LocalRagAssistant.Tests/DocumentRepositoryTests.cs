using LocalRagAssistant.Data;
using LocalRagAssistant.Models;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LocalRagAssistant.Tests;

public sealed class DocumentRepositoryTests : IDisposable
{
    private readonly string _dbPath;
    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly SqliteDocumentRepository _documentRepository;
    private readonly SqliteChatHistoryRepository _historyRepository;

    public DocumentRepositoryTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"rag-doc-test-{Guid.NewGuid():N}.db");
        var options = Options.Create(new DatabaseOptions
        {
            ConnectionString = $"Data Source={_dbPath}"
        });

        _connectionFactory = new SqliteConnectionFactory(options);
        _documentRepository = new SqliteDocumentRepository(
            _connectionFactory,
            NullLogger<SqliteDocumentRepository>.Instance);
        _historyRepository = new SqliteChatHistoryRepository(
            _connectionFactory,
            NullLogger<SqliteChatHistoryRepository>.Instance);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }

    [Fact]
    public async Task DeleteDocumentAsync_DeletesDocumentAndCascadesChunks_WithoutDeletingChatHistory()
    {
        await _documentRepository.InitializeAsync();

        IReadOnlyList<(DocumentChunk Chunk, float[] Embedding)> chunks =
        [
            (new DocumentChunk("test-doc.pdf", 1, 0, "First chunk text.", 3), [0.1f, 0.2f, 0.3f]),
            (new DocumentChunk("test-doc.pdf", 2, 1, "Second chunk text.", 3), [0.4f, 0.5f, 0.6f])
        ];

        long docId = await _documentRepository.SaveDocumentWithChunksAsync(
            "test-doc.pdf",
            "abc123hash",
            pageCount: 2,
            chunks);

        await _historyRepository.SaveMessageAsync(
            "What is in test-doc?",
            "First chunk text.",
            [new SourceCitation("test-doc.pdf", 1, 0.9, 1.0, 1.05)],
            chatModelCalled: true);

        var deleted = await _documentRepository.DeleteDocumentAsync(docId);

        Assert.NotNull(deleted);
        Assert.Equal(docId, deleted.DeletedDocumentId);
        Assert.Equal("test-doc.pdf", deleted.FileName);
        Assert.Equal(2, deleted.DeletedChunks);

        var stats = await _documentRepository.GetStorageStatsAsync();
        Assert.Equal(0, stats.DocumentCount);
        Assert.Equal(0, stats.ChunkCount);

        var secondDelete = await _documentRepository.DeleteDocumentAsync(docId);
        Assert.Null(secondDelete);

        var history = await _historyRepository.GetRecentMessagesAsync(50);
        Assert.Single(history);
    }
}
