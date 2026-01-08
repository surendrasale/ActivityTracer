namespace AgentTracing.Core.Models;

/// <summary>
/// Represents information about knowledge base/vector store operations
/// </summary>
public class KnowledgeBaseOperationInfo
{
    /// <summary>
    /// Unique identifier for this operation
    /// </summary>
    public string OperationId { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Name of the knowledge base/collection
    /// </summary>
    public string KnowledgeBaseName { get; set; } = string.Empty;

    /// <summary>
    /// Type of vector store (Pinecone, Qdrant, Weaviate, etc.)
    /// </summary>
    public string VectorStoreType { get; set; } = string.Empty;

    /// <summary>
    /// Type of operation (Query, Insert, Update, Delete)
    /// </summary>
    public KnowledgeBaseOperationType OperationType { get; set; }

    /// <summary>
    /// Query text if this is a search operation
    /// </summary>
    public string? QueryText { get; set; }

    /// <summary>
    /// Query embedding if provided
    /// </summary>
    public List<float>? QueryEmbeddingSample { get; set; }

    /// <summary>
    /// Number of results requested
    /// </summary>
    public int? TopK { get; set; }

    /// <summary>
    /// Number of results returned
    /// </summary>
    public int ResultCount { get; set; }

    /// <summary>
    /// Retrieved documents
    /// </summary>
    public List<RetrievedDocument>? Documents { get; set; }

    /// <summary>
    /// Minimum relevance score threshold
    /// </summary>
    public double? MinRelevanceScore { get; set; }

    /// <summary>
    /// Maximum relevance score in results
    /// </summary>
    public double? MaxRelevanceScore { get; set; }

    /// <summary>
    /// Average relevance score in results
    /// </summary>
    public double? AverageRelevanceScore { get; set; }

    /// <summary>
    /// Filters applied to the query
    /// </summary>
    public Dictionary<string, object>? Filters { get; set; }

    /// <summary>
    /// Namespace/partition used
    /// </summary>
    public string? Namespace { get; set; }

    /// <summary>
    /// Index name
    /// </summary>
    public string? IndexName { get; set; }

    /// <summary>
    /// Processing time in milliseconds
    /// </summary>
    public long ProcessingTimeMs { get; set; }

    /// <summary>
    /// Whether hybrid search was used
    /// </summary>
    public bool IsHybridSearch { get; set; }

    /// <summary>
    /// Sparse vector weight (for hybrid search)
    /// </summary>
    public double? SparseWeight { get; set; }

    /// <summary>
    /// Dense vector weight (for hybrid search)
    /// </summary>
    public double? DenseWeight { get; set; }

    /// <summary>
    /// Reranking model used if any
    /// </summary>
    public string? RerankingModel { get; set; }

    /// <summary>
    /// Additional metadata
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Types of knowledge base operations
/// </summary>
public enum KnowledgeBaseOperationType
{
    Query,
    Insert,
    Update,
    Delete,
    Upsert,
    BatchInsert,
    BatchDelete
}

/// <summary>
/// Represents a document retrieved from the knowledge base
/// </summary>
public class RetrievedDocument
{
    /// <summary>
    /// Document identifier
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Document content/text
    /// </summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// Content preview (truncated for logging)
    /// </summary>
    public string? ContentPreview { get; set; }

    /// <summary>
    /// Relevance/similarity score
    /// </summary>
    public double Score { get; set; }

    /// <summary>
    /// Document metadata
    /// </summary>
    public Dictionary<string, object>? Metadata { get; set; }

    /// <summary>
    /// Source of the document
    /// </summary>
    public string? Source { get; set; }

    /// <summary>
    /// Document type
    /// </summary>
    public string? DocumentType { get; set; }

    /// <summary>
    /// Chunk index if document was chunked
    /// </summary>
    public int? ChunkIndex { get; set; }

    /// <summary>
    /// Total chunks for this source document
    /// </summary>
    public int? TotalChunks { get; set; }

    /// <summary>
    /// Creates a preview-only version for logging
    /// </summary>
    public RetrievedDocument ToPreview(int maxLength = 200)
    {
        return new RetrievedDocument
        {
            Id = Id,
            Content = string.Empty, // Don't include full content in logs
            ContentPreview = Content.Length > maxLength 
                ? Content[..maxLength] + "..." 
                : Content,
            Score = Score,
            Metadata = Metadata,
            Source = Source,
            DocumentType = DocumentType,
            ChunkIndex = ChunkIndex,
            TotalChunks = TotalChunks
        };
    }
}
