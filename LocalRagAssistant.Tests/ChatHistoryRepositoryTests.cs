using LocalRagAssistant.Data;
using LocalRagAssistant.Models;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LocalRagAssistant.Tests;

public sealed class ChatHistoryRepositoryTests : IDisposable
{
    private readonly string _dbPath;
    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly SqliteChatHistoryRepository _repository;

    public ChatHistoryRepositoryTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"rag-history-test-{Guid.NewGuid():N}.db");
        var options = Options.Create(new DatabaseOptions
        {
            ConnectionString = $"Data Source={_dbPath}"
        });

        _connectionFactory = new SqliteConnectionFactory(options);
        _repository = new SqliteChatHistoryRepository(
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
    public async Task SaveAndGetRecentMessages_PersistsQuestionAnswerAndSources()
    {
        await _connectionFactory.InitializeSchemaAsync();
        IReadOnlyList<SourceCitation> sources =
        [
            new SourceCitation("sample-10-pages.pdf", 3, 0.7086, 1.0, 0.8586)
        ];

        long id = await _repository.SaveMessageAsync(
            "What is sentence-aware chunking?",
            "Sentence-aware chunking keeps complete thoughts intact.",
            sources,
            chatModelCalled: true);

        var items = await _repository.GetRecentMessagesAsync(50);

        Assert.True(id > 0);
        var saved = Assert.Single(items);
        Assert.Equal(id, saved.Id);
        Assert.Equal("What is sentence-aware chunking?", saved.Question);
        Assert.Equal("Sentence-aware chunking keeps complete thoughts intact.", saved.Answer);
        Assert.True(saved.ChatModelCalled);
        var citation = Assert.Single(saved.Sources);
        Assert.Equal("sample-10-pages.pdf", citation.FileName);
        Assert.Equal(3, citation.PageNumber);
    }

    [Fact]
    public async Task GetRecentMessages_ReturnsLastNNewestFirst()
    {
        await _connectionFactory.InitializeSchemaAsync();

        for (int i = 1; i <= 5; i++)
        {
            await _repository.SaveMessageAsync(
                $"Question {i}",
                $"Answer {i}",
                [],
                chatModelCalled: false);
        }

        var recent = await _repository.GetRecentMessagesAsync(3);

        Assert.Equal(3, recent.Count);
        Assert.Equal("Question 5", recent[0].Question);
        Assert.Equal("Question 4", recent[1].Question);
        Assert.Equal("Question 3", recent[2].Question);
    }

    [Fact]
    public async Task ClearHistory_RemovesAllSavedMessages()
    {
        await _connectionFactory.InitializeSchemaAsync();
        await _repository.SaveMessageAsync("Q1", "A1", [], chatModelCalled: true);
        await _repository.SaveMessageAsync("Q2", "A2", [], chatModelCalled: false);

        int deleted = await _repository.ClearHistoryAsync();
        var remaining = await _repository.GetRecentMessagesAsync(50);

        Assert.Equal(2, deleted);
        Assert.Empty(remaining);
    }
}
