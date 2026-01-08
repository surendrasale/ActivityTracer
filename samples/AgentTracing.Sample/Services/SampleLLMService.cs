using AgentTracing.Decorators.ServiceDecorators;

namespace AgentTracing.Sample.Services;

/// <summary>
/// Sample LLM service implementation for demonstration
/// In production, this would call OpenAI, Azure OpenAI, Anthropic, etc.
/// </summary>
public class SampleLLMService : ILLMService
{
    private readonly ILogger<SampleLLMService> _logger;
    private static readonly Random _random = new();

    public SampleLLMService(ILogger<SampleLLMService> logger)
    {
        _logger = logger;
    }

    public async Task<LLMResponse> GenerateAsync(LLMRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Generating response for model {Model}", request.ModelName);

        // Simulate LLM processing time
        await Task.Delay(Random.Shared.Next(500, 2000), cancellationToken);

        // Generate a sample response
        var response = GenerateSampleResponse(request.UserPrompt);

        var inputTokens = EstimateTokens(request.SystemPrompt + request.UserPrompt);
        var outputTokens = EstimateTokens(response);

        return new LLMResponse
        {
            Content = response,
            FinishReason = "stop",
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
            RequestId = Guid.NewGuid().ToString()
        };
    }

    public async IAsyncEnumerable<string> GenerateStreamingAsync(
        LLMRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Starting streaming generation for model {Model}", request.ModelName);

        var response = GenerateSampleResponse(request.UserPrompt);
        var words = response.Split(' ');

        foreach (var word in words)
        {
            if (cancellationToken.IsCancellationRequested)
                yield break;

            // Simulate streaming delay
            await Task.Delay(Random.Shared.Next(30, 100), cancellationToken);

            yield return word + " ";
        }
    }

    private static string GenerateSampleResponse(string prompt)
    {
        var responses = new[]
        {
            "Based on my analysis, I can help you with that request. Here's what I found: The solution involves several steps that we can work through together. First, let's understand the core problem, then we can implement the necessary changes.",
            "I understand your question. Let me provide a comprehensive answer. The key points to consider are the context of your request, the available options, and the best approach to achieve your goals efficiently.",
            "That's an interesting question! Here's my perspective on this topic. There are multiple factors to consider, and I'll break down each one to give you a clear understanding of the situation.",
            "Thank you for your inquiry. Based on the information provided, I recommend the following approach: We should start by analyzing the requirements, then proceed with implementation, and finally validate the results.",
            "I've processed your request and here are my findings. The analysis reveals several important insights that will help guide our next steps. Let me elaborate on each point."
        };

        return responses[_random.Next(responses.Length)];
    }

    private static int EstimateTokens(string? text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        // Rough estimate: ~4 characters per token
        return text.Length / 4;
    }
}
