using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using AgentTracing.Decorators.ServiceDecorators;

namespace AgentTracing.Sample.Services;

/// <summary>
/// Main agent service that orchestrates all operations with tracing
/// </summary>
public interface IAgentService
{
    Task<AgentResponse> ProcessAsync(AgentRequest request, CancellationToken cancellationToken = default);
    IAsyncEnumerable<string> ProcessStreamingAsync(AgentRequest request, CancellationToken cancellationToken = default);
}

public class AgentRequest
{
    public string SessionId { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool UseTools { get; set; } = true;
    public bool UseKnowledgeBase { get; set; } = true;
}

public class AgentResponse
{
    public string SessionId { get; set; } = string.Empty;
    public string Response { get; set; } = string.Empty;
    public List<string>? Sources { get; set; }
    public List<string>? ToolsUsed { get; set; }
    public int TokensUsed { get; set; }
}

public class AgentService : IAgentService
{
    private readonly IAgentTracer _tracer;
    private readonly ILLMService _llmService;
    private readonly IEmbeddingService _embeddingService;
    private readonly IKnowledgeBaseService _knowledgeBaseService;
    private readonly IToolService _toolService;
    private readonly SampleMemoryService _memoryService;
    private readonly ILogger<AgentService> _logger;

    public AgentService(
        IAgentTracer tracer,
        ILLMService llmService,
        IEmbeddingService embeddingService,
        IKnowledgeBaseService knowledgeBaseService,
        IToolService toolService,
        SampleMemoryService memoryService,
        ILogger<AgentService> logger)
    {
        _tracer = tracer;
        _llmService = llmService;
        _embeddingService = embeddingService;
        _knowledgeBaseService = knowledgeBaseService;
        _toolService = toolService;
        _memoryService = memoryService;
        _logger = logger;
    }

    public async Task<AgentResponse> ProcessAsync(AgentRequest request, CancellationToken cancellationToken = default)
    {
        var response = new AgentResponse
        {
            SessionId = request.SessionId,
            Sources = new List<string>(),
            ToolsUsed = new List<string>()
        };

        // Step 1: Retrieve conversation history
        using (var memoryScope = _tracer.StartActivity(ActivityType.MemoryRetrieve, "Memory.RetrieveHistory"))
        {
            var messages = await _memoryService.GetMessagesAsync(request.SessionId, 10, cancellationToken);
            memoryScope.AddMetric("memory.messages_retrieved", messages.Count);
            memoryScope.Complete(new { messageCount = messages.Count });
        }

        // Step 2: Store the new user message
        using (var storeScope = _tracer.StartActivity(ActivityType.MemoryStore, "Memory.StoreMessage"))
        {
            await _memoryService.AddMessageAsync(request.SessionId, new ConversationMessage
            {
                Role = "user",
                Content = request.Message,
                Timestamp = DateTimeOffset.UtcNow
            }, cancellationToken);
            storeScope.Complete();
        }

        // Step 3: Generate query embedding and search knowledge base
        if (request.UseKnowledgeBase)
        {
            using var kbScope = _tracer.StartActivity(ActivityType.KnowledgeBaseQuery, "KnowledgeBase.Search");
            
            // Generate embedding for the query
            var queryEmbedding = await _embeddingService.GenerateEmbeddingAsync(request.Message, cancellationToken);

            // Search knowledge base
            var searchResults = await _knowledgeBaseService.SearchAsync(new SearchRequest
            {
                Query = request.Message,
                QueryEmbedding = queryEmbedding,
                TopK = 3,
                MinRelevanceScore = 0.5
            }, cancellationToken);

            foreach (var result in searchResults)
            {
                response.Sources.Add(result.Source ?? result.DocumentId);
            }

            kbScope.AddMetric("kb.result_count", searchResults.Count);
            kbScope.Complete(new { resultCount = searchResults.Count });
        }

        // Step 4: Execute tools if needed
        if (request.UseTools && ShouldUseTool(request.Message))
        {
            using var toolScope = _tracer.StartActivity(ActivityType.ToolCalling, "Tools.Execute");
            
            var toolName = DetermineToolToUse(request.Message);
            var toolResult = await _toolService.ExecuteToolAsync(new ToolRequest
            {
                ToolName = toolName,
                ToolType = ToolType.Function,
                Parameters = ExtractToolParameters(request.Message, toolName)
            }, cancellationToken);

            if (toolResult.IsSuccess)
            {
                response.ToolsUsed.Add(toolName);
            }

            toolScope.AddTag("tool.name", toolName);
            toolScope.AddTag("tool.success", toolResult.IsSuccess.ToString());
            toolScope.Complete(new { toolName, success = toolResult.IsSuccess });
        }

        // Step 5: Generate LLM response
        var llmRequest = new LLMRequest
        {
            ModelName = "gpt-4",
            SystemPrompt = "You are a helpful AI assistant with access to tools and knowledge base.",
            UserPrompt = request.Message,
            Temperature = 0.7,
            MaxTokens = 1000
        };

        var llmResponse = await _llmService.GenerateAsync(llmRequest, cancellationToken);
        
        response.Response = llmResponse.Content;
        response.TokensUsed = llmResponse.InputTokens + llmResponse.OutputTokens;

        // Step 6: Store assistant response
        using (var storeScope = _tracer.StartActivity(ActivityType.MemoryStore, "Memory.StoreResponse"))
        {
            await _memoryService.AddMessageAsync(request.SessionId, new ConversationMessage
            {
                Role = "assistant",
                Content = llmResponse.Content,
                Timestamp = DateTimeOffset.UtcNow
            }, cancellationToken);
            storeScope.Complete();
        }

        return response;
    }

    public async IAsyncEnumerable<string> ProcessStreamingAsync(
        AgentRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // Simplified streaming - just pass through to LLM streaming
        var llmRequest = new LLMRequest
        {
            ModelName = "gpt-4",
            SystemPrompt = "You are a helpful AI assistant.",
            UserPrompt = request.Message,
            Temperature = 0.7,
            Stream = true
        };

        await foreach (var chunk in _llmService.GenerateStreamingAsync(llmRequest, cancellationToken))
        {
            yield return chunk;
        }
    }

    private static bool ShouldUseTool(string message)
    {
        var toolKeywords = new[] { "calculate", "weather", "search", "time", "translate", "what time", "what is" };
        return toolKeywords.Any(k => message.Contains(k, StringComparison.OrdinalIgnoreCase));
    }

    private static string DetermineToolToUse(string message)
    {
        var lower = message.ToLowerInvariant();
        
        if (lower.Contains("calculate") || lower.Contains("math"))
            return "calculator";
        if (lower.Contains("weather"))
            return "weather";
        if (lower.Contains("search") || lower.Contains("find"))
            return "search";
        if (lower.Contains("time") || lower.Contains("date"))
            return "datetime";
        if (lower.Contains("translate"))
            return "translator";

        return "search";
    }

    private static Dictionary<string, object> ExtractToolParameters(string message, string toolName)
    {
        // Simple parameter extraction (in production, use LLM for this)
        return toolName switch
        {
            "calculator" => new() { ["expression"] = ExtractExpression(message) },
            "weather" => new() { ["location"] = ExtractLocation(message) },
            "search" => new() { ["query"] = message },
            "datetime" => new() { ["timezone"] = "UTC" },
            "translator" => new() { ["text"] = message, ["targetLanguage"] = "Spanish" },
            _ => new()
        };
    }

    private static string ExtractExpression(string message)
    {
        // Very simple extraction
        var words = message.Split(' ');
        foreach (var word in words)
        {
            if (word.Any(char.IsDigit))
                return word;
        }
        return "1 + 1";
    }

    private static string ExtractLocation(string message)
    {
        // Very simple extraction
        var words = message.Split(' ');
        var inIdx = Array.FindIndex(words, w => w.Equals("in", StringComparison.OrdinalIgnoreCase));
        if (inIdx >= 0 && inIdx < words.Length - 1)
            return words[inIdx + 1];
        return "New York";
    }
}
