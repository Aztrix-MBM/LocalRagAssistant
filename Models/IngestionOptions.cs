namespace LocalRagAssistant.Models;

/// <summary>
/// Configuration settings for document ingestion, upload limits, and text chunking.
/// </summary>
public sealed class IngestionOptions
{
    public const string SectionName = "Ingestion";

    /// <summary>
    /// Default path to the input file when none is passed on the command line.
    /// </summary>
    public string InputFilePath { get; set; } = string.Empty;

    /// <summary>
    /// Target number of words per chunk.
    /// </summary>
    public int TargetChunkWords { get; set; } = 400;

    /// <summary>
    /// Target number of overlapping words carried over between consecutive chunks.
    /// </summary>
    public int OverlapWords { get; set; } = 50;

    /// <summary>
    /// Maximum allowed uploaded file size in megabytes.
    /// </summary>
    public int MaxUploadSizeMb { get; set; } = 20;

    /// <summary>
    /// Allowed file extensions (including leading dot) for ingestion.
    /// </summary>
    public string[] AllowedExtensions { get; set; } = [];

    /// <summary>
    /// Maximum allowed uploaded file size in bytes.
    /// </summary>
    public long MaxUploadSizeBytes => (long)MaxUploadSizeMb * 1024 * 1024;
}
