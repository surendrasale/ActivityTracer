using AgentTracing.Decorators.ServiceDecorators;

namespace AgentTracing.Sample.Services;

/// <summary>
/// Sample knowledge base service implementation for demonstration
/// </summary>
public class SampleKnowledgeBaseService : IKnowledgeBaseService
{
    private readonly ILogger<SampleKnowledgeBaseService> _logger;
    private readonly List<Document> _documents = new();
    private static readonly object _lock = new();

    public SampleKnowledgeBaseService(ILogger<SampleKnowledgeBaseService> logger)
    {
        _logger = logger;
        InitializeSampleDocuments();
    }

    private void InitializeSampleDocuments()
    {
        var sampleDocs = new[]
        {
            new Document
            {
                Id = "doc1",
                Content = "The agent tracing framework provides comprehensive activity logging and distributed tracing for AI systems. It supports OpenTelemetry integration and multiple storage backends.",
                Source = "documentation",
                Metadata = new() { ["category"] = "overview" }
            },
            new Document
            {
                Id = "doc2",
                Content = "Memory operations include retrieving conversation history, storing new messages, and managing session context. The framework tracks token usage and processing times.",
                Source = "documentation",
                Metadata = new() { ["category"] = "memory" }
            },
            new Document
            {
                Id = "doc3",
                Content = "Tool execution is traced with full context including thinking phase, tool selection, parameter capture, and result processing. Retry logic is automatically monitored.",
                Source = "documentation",
                Metadata = new() { ["category"] = "tools" }
            },
            new Document
            {
                Id = "doc4",
                Content = "LLM operations capture model name, token counts, generation time, and estimated costs. Both streaming and non-streaming modes are supported.",
                Source = "documentation",
                Metadata = new() { ["category"] = "llm" }
            },
            new Document
            {
                Id = "doc5",
                Content = "Knowledge base queries track the search parameters, relevance scores, and retrieved documents. Hybrid search and reranking operations are also logged.",
                Source = "documentation",
                Metadata = new() { ["category"] = "retrieval" }
            }
        };

        lock (_lock)
        {
            _documents.AddRange(sampleDocs);
        }
    }

    public async Task<IReadOnlyList<SearchResult>> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Searching knowledge base for: {Query}", request.Query);

        // Simulate search time
        await Task.Delay(Random.Shared.Next(100, 300), cancellationToken);

        List<Document> docs;
        lock (_lock)
        {
            docs = _documents.ToList();
        }

        // Simple keyword-based search simulation
        var queryWords = request.Query.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var results = docs
            .Select(d => new
            {
                Document = d,
                Score = CalculateRelevanceScore(d.Content, queryWords)
            })
            .Where(x => x.Score > 0 || request.MinRelevanceScore == null || x.Score >= request.MinRelevanceScore)
            .OrderByDescending(x => x.Score)
            .Take(request.TopK)
            .Select(x => new SearchResult
            {
                DocumentId = x.Document.Id,
                Content = x.Document.Content,
                Score = x.Score,
                Source = x.Document.Source,
                Metadata = x.Document.Metadata
            })
            .ToList();

        return results;
    }

    public async Task IndexDocumentAsync(Document document, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Indexing document: {Id}", document.Id);

        // Simulate indexing time
        await Task.Delay(Random.Shared.Next(50, 150), cancellationToken);

        lock (_lock)
        {
            var existing = _documents.FindIndex(d => d.Id == document.Id);
            if (existing >= 0)
            {
                _documents[existing] = document;
            }
            else
            {
                _documents.Add(document);
            }
        }
    }

    public async Task IndexDocumentsBatchAsync(IReadOnlyList<Document> documents, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Batch indexing {Count} documents", documents.Count);

        // Simulate batch indexing time
        await Task.Delay(Random.Shared.Next(200, 500), cancellationToken);

        lock (_lock)
        {
            foreach (var document in documents)
            {
                var existing = _documents.FindIndex(d => d.Id == document.Id);
                if (existing >= 0)
                {
                    _documents[existing] = document;
                }
                else
                {
                    _documents.Add(document);
                }
            }
        }
    }

    public async Task DeleteDocumentAsync(string documentId, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Deleting document: {Id}", documentId);

        await Task.Delay(Random.Shared.Next(30, 100), cancellationToken);

        lock (_lock)
        {
            _documents.RemoveAll(d => d.Id == documentId);
        }
    }

    private static double CalculateRelevanceScore(string content, string[] queryWords)
    {
        var contentLower = content.ToLowerInvariant();
        var matches = queryWords.Count(word => contentLower.Contains(word));
        return (double)matches / queryWords.Length;
    }
}
