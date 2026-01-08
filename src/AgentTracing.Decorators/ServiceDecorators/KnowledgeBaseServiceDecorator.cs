using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using Microsoft.Extensions.Logging;

namespace AgentTracing.Decorators.ServiceDecorators;

/// <summary>
/// Interface for knowledge base/vector store services
/// </summary>
public interface IKnowledgeBaseService
{
    Task<IReadOnlyList<SearchResult>> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default);
    Task IndexDocumentAsync(Document document, CancellationToken cancellationToken = default);
    Task IndexDocumentsBatchAsync(IReadOnlyList<Document> documents, CancellationToken cancellationToken = default);
    Task DeleteDocumentAsync(string documentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Search request model
/// </summary>
public class SearchRequest
{
    public string Query { get; set; } = string.Empty;
    public float[]? QueryEmbedding { get; set; }
    public int TopK { get; set; } = 10;
    public double? MinRelevanceScore { get; set; }
    public Dictionary<string, object>? Filters { get; set; }
    public string? Namespace { get; set; }
    public bool UseHybridSearch { get; set; }
}

/// <summary>
/// Search result model
/// </summary>
public class SearchResult
{
    public string DocumentId { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public double Score { get; set; }
    public Dictionary<string, object>? Metadata { get; set; }
    public string? Source { get; set; }
}

/// <summary>
/// Document model
/// </summary>
public class Document
{
    public string Id { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public float[]? Embedding { get; set; }
    public Dictionary<string, object>? Metadata { get; set; }
    public string? Source { get; set; }
}

/// <summary>
/// Decorator that adds tracing to knowledge base services
/// </summary>
public class TracedKnowledgeBaseService : IKnowledgeBaseService
{
    private readonly IKnowledgeBaseService _inner;
    private readonly IAgentTracer _tracer;
    private readonly ILogger<TracedKnowledgeBaseService> _logger;
    private readonly KnowledgeBaseTracingOptions _options;

    public TracedKnowledgeBaseService(
        IKnowledgeBaseService inner,
        IAgentTracer tracer,
        ILogger<TracedKnowledgeBaseService> logger,
        KnowledgeBaseTracingOptions? options = null)
    {
        _inner = inner;
        _tracer = tracer;
        _logger = logger;
        _options = options ?? new KnowledgeBaseTracingOptions();
    }

    public async Task<IReadOnlyList<SearchResult>> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default)
    {
        var info = new KnowledgeBaseOperationInfo
        {
            KnowledgeBaseName = _options.KnowledgeBaseName,
            VectorStoreType = _options.VectorStoreType,
            OperationType = KnowledgeBaseOperationType.Query,
            QueryText = _options.CaptureQueryText ? request.Query : null,
            TopK = request.TopK,
            MinRelevanceScore = request.MinRelevanceScore,
            Filters = request.Filters,
            Namespace = request.Namespace,
            IsHybridSearch = request.UseHybridSearch
        };

        if (request.QueryEmbedding != null && _options.CaptureEmbeddingSample)
        {
            info.QueryEmbeddingSample = request.QueryEmbedding.Take(5).ToList();
        }

        using var scope = _tracer.RecordKnowledgeBaseOperation(info);

        try
        {
            var startTime = DateTimeOffset.UtcNow;
            var results = await _inner.SearchAsync(request, cancellationToken);
            var endTime = DateTimeOffset.UtcNow;

            var processingTime = (long)(endTime - startTime).TotalMilliseconds;

            scope.AddMetric("kb.result_count", results.Count);
            scope.AddMetric("kb.processing_time_ms", processingTime);

            if (results.Any())
            {
                scope.AddMetric("kb.max_relevance_score", results.Max(r => r.Score));
                scope.AddMetric("kb.min_relevance_score", results.Min(r => r.Score));
                scope.AddMetric("kb.avg_relevance_score", results.Average(r => r.Score));
            }

            // Capture document previews
            if (_options.CaptureDocumentPreviews)
            {
                var documentPreviews = results.Select(r => new RetrievedDocument
                {
                    Id = r.DocumentId,
                    ContentPreview = r.Content.Length > _options.MaxContentPreviewLength
                        ? r.Content[.._options.MaxContentPreviewLength] + "..."
                        : r.Content,
                    Score = r.Score,
                    Source = r.Source,
                    Metadata = r.Metadata
                }.ToPreview(_options.MaxContentPreviewLength)).ToList();

                scope.SetResponse(new
                {
                    count = results.Count,
                    documents = documentPreviews,
                    processingTimeMs = processingTime
                });
            }
            else
            {
                scope.SetResponse(new
                {
                    count = results.Count,
                    maxScore = results.Any() ? results.Max(r => r.Score) : 0,
                    processingTimeMs = processingTime
                });
            }

            scope.Complete();
            return results;
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            _logger.LogError(ex, "Knowledge base search failed");
            throw;
        }
    }

    public async Task IndexDocumentAsync(Document document, CancellationToken cancellationToken = default)
    {
        var info = new KnowledgeBaseOperationInfo
        {
            KnowledgeBaseName = _options.KnowledgeBaseName,
            VectorStoreType = _options.VectorStoreType,
            OperationType = KnowledgeBaseOperationType.Insert,
            ResultCount = 1
        };

        using var scope = _tracer.RecordKnowledgeBaseOperation(info);
        scope.AddTag("kb.document_id", document.Id);

        try
        {
            var startTime = DateTimeOffset.UtcNow;
            await _inner.IndexDocumentAsync(document, cancellationToken);
            var endTime = DateTimeOffset.UtcNow;

            scope.AddMetric("kb.processing_time_ms", (endTime - startTime).TotalMilliseconds);
            scope.AddMetric("kb.content_length", document.Content.Length);

            scope.Complete();
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            _logger.LogError(ex, "Document indexing failed for {DocumentId}", document.Id);
            throw;
        }
    }

    public async Task IndexDocumentsBatchAsync(IReadOnlyList<Document> documents, CancellationToken cancellationToken = default)
    {
        var info = new KnowledgeBaseOperationInfo
        {
            KnowledgeBaseName = _options.KnowledgeBaseName,
            VectorStoreType = _options.VectorStoreType,
            OperationType = KnowledgeBaseOperationType.BatchInsert,
            ResultCount = documents.Count
        };

        using var scope = _tracer.RecordKnowledgeBaseOperation(info);
        scope.AddMetric("kb.batch_size", documents.Count);

        try
        {
            var startTime = DateTimeOffset.UtcNow;
            await _inner.IndexDocumentsBatchAsync(documents, cancellationToken);
            var endTime = DateTimeOffset.UtcNow;

            var processingTime = (endTime - startTime).TotalMilliseconds;
            scope.AddMetric("kb.processing_time_ms", processingTime);
            scope.AddMetric("kb.avg_time_per_document_ms", processingTime / documents.Count);
            scope.AddMetric("kb.total_content_length", documents.Sum(d => d.Content.Length));

            scope.SetResponse(new
            {
                indexed = documents.Count,
                processingTimeMs = processingTime
            });

            scope.Complete();
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            _logger.LogError(ex, "Batch document indexing failed for {Count} documents", documents.Count);
            throw;
        }
    }

    public async Task DeleteDocumentAsync(string documentId, CancellationToken cancellationToken = default)
    {
        var info = new KnowledgeBaseOperationInfo
        {
            KnowledgeBaseName = _options.KnowledgeBaseName,
            VectorStoreType = _options.VectorStoreType,
            OperationType = KnowledgeBaseOperationType.Delete
        };

        using var scope = _tracer.RecordKnowledgeBaseOperation(info);
        scope.AddTag("kb.document_id", documentId);

        try
        {
            await _inner.DeleteDocumentAsync(documentId, cancellationToken);
            scope.Complete();
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            _logger.LogError(ex, "Document deletion failed for {DocumentId}", documentId);
            throw;
        }
    }
}

/// <summary>
/// Options for knowledge base tracing
/// </summary>
public class KnowledgeBaseTracingOptions
{
    public string KnowledgeBaseName { get; set; } = "default";
    public string VectorStoreType { get; set; } = "unknown";
    public bool CaptureQueryText { get; set; } = true;
    public bool CaptureDocumentPreviews { get; set; } = true;
    public bool CaptureEmbeddingSample { get; set; } = false;
    public int MaxContentPreviewLength { get; set; } = 200;
}
