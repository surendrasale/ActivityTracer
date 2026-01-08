namespace AgentTracing.Core.Models;

/// <summary>
/// Represents information about query processing operations
/// </summary>
public class QueryOperationInfo
{
    /// <summary>
    /// Unique identifier for this operation
    /// </summary>
    public string OperationId { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Type of query operation
    /// </summary>
    public QueryOperationType OperationType { get; set; }

    /// <summary>
    /// Original user query
    /// </summary>
    public string OriginalQuery { get; set; } = string.Empty;

    /// <summary>
    /// Transformed/processed query
    /// </summary>
    public string? TransformedQuery { get; set; }

    /// <summary>
    /// Standalone query (for multi-turn conversations)
    /// </summary>
    public string? StandaloneQuery { get; set; }

    /// <summary>
    /// Whether query was transformed
    /// </summary>
    public bool WasTransformed { get; set; }

    /// <summary>
    /// Transformation method used
    /// </summary>
    public string? TransformationMethod { get; set; }

    /// <summary>
    /// Extracted entities from query
    /// </summary>
    public List<ExtractedEntity>? ExtractedEntities { get; set; }

    /// <summary>
    /// Detected intent
    /// </summary>
    public string? DetectedIntent { get; set; }

    /// <summary>
    /// Intent confidence score
    /// </summary>
    public double? IntentConfidence { get; set; }

    /// <summary>
    /// Keywords extracted
    /// </summary>
    public List<string>? Keywords { get; set; }

    /// <summary>
    /// Query language detected
    /// </summary>
    public string? DetectedLanguage { get; set; }

    /// <summary>
    /// Whether query contains sensitive content
    /// </summary>
    public bool? ContainsSensitiveContent { get; set; }

    /// <summary>
    /// Query complexity score
    /// </summary>
    public double? ComplexityScore { get; set; }

    /// <summary>
    /// Processing time in milliseconds
    /// </summary>
    public long ProcessingTimeMs { get; set; }

    /// <summary>
    /// Sub-queries generated (for decomposition)
    /// </summary>
    public List<string>? SubQueries { get; set; }

    /// <summary>
    /// Additional metadata
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Types of query operations
/// </summary>
public enum QueryOperationType
{
    Preparation,
    Transformation,
    Decomposition,
    StandaloneGeneration,
    IntentDetection,
    EntityExtraction,
    LanguageDetection,
    Validation
}

/// <summary>
/// Represents an extracted entity from a query
/// </summary>
public class ExtractedEntity
{
    /// <summary>
    /// Entity type (person, organization, date, etc.)
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Entity value
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Confidence score
    /// </summary>
    public double? Confidence { get; set; }

    /// <summary>
    /// Start position in original text
    /// </summary>
    public int? StartIndex { get; set; }

    /// <summary>
    /// End position in original text
    /// </summary>
    public int? EndIndex { get; set; }

    /// <summary>
    /// Normalized/canonical form
    /// </summary>
    public string? NormalizedValue { get; set; }
}
