namespace LocalRagAssistant.Models;

/// <summary>
/// Configuration settings for SQLite persistence.
/// </summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// SQLite connection string (for example, Data Source=Data/rag.db).
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;
}
