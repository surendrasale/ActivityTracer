namespace AgentTracing.Core.Models;

/// <summary>
/// Represents information about embedding generation operations
/// </summary>
public class EmbeddingOperationInfo
{
    /// <summary>
    /// Unique identifier for this embedding operation
    /// </summary>
    public string OperationId { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Model used for embedding generation
    /// </summary>
    public string ModelName { get; set; } = string.Empty;

    /// <summary>
    /// Type of embedding model
    /// </summary>
    public EmbeddingModelType ModelType { get; set; }

    /// <summary>
    /// Model version
    /// </summary>
    public string? ModelVersion { get; set; }

    /// <summary>
    /// Provider of the embedding model
    /// </summary>
    public string? Provider { get; set; }

    /// <summary>
    /// Number of dimensions in the embedding vector
    /// </summary>
    public int Dimensions { get; set; }

    /// <summary>
    /// Input text that was embedded
    /// </summary>
    public string? InputText { get; set; }

    /// <summary>
    /// Input texts for batch operations
    /// </summary>
    public List<string>? InputTexts { get; set; }

    /// <summary>
    /// Number of texts embedded
    /// </summary>
    public int TextCount { get; set; } = 1;

    /// <summary>
    /// Total characters processed
    /// </summary>
    public int TotalCharacters { get; set; }

    /// <summary>
    /// Total tokens used
    /// </summary>
    public int? TokensUsed { get; set; }

    /// <summary>
    /// Generated embedding vector (first 10 values for logging)
    /// </summary>
    public List<float>? EmbeddingSample { get; set; }

    /// <summary>
    /// Processing time in milliseconds
    /// </summary>
    public long ProcessingTimeMs { get; set; }

    /// <summary>
    /// Whether batch processing was used
    /// </summary>
    public bool IsBatchOperation { get; set; }

    /// <summary>
    /// Batch size if batch operation
    /// </summary>
    public int? BatchSize { get; set; }

    /// <summary>
    /// Estimated cost in USD
    /// </summary>
    public decimal? EstimatedCostUsd { get; set; }

    /// <summary>
    /// Provider request ID
    /// </summary>
    public string? ProviderRequestId { get; set; }

    /// <summary>
    /// Additional metadata
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Represents a single embedding result
/// </summary>
public class EmbeddingResult
{
    /// <summary>
    /// Index in batch
    /// </summary>
    public int Index { get; set; }

    /// <summary>
    /// Original input text
    /// </summary>
    public string InputText { get; set; } = string.Empty;

    /// <summary>
    /// The embedding vector
    /// </summary>
    public float[] Embedding { get; set; } = Array.Empty<float>();

    /// <summary>
    /// Token count for this text
    /// </summary>
    public int? TokenCount { get; set; }
}
