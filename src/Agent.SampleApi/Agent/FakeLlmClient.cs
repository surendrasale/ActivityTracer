namespace Agent.SampleApi.Agent;

public sealed class FakeLlmClient : ILlmClient
{
    public async Task<LlmResult> GenerateAsync(string prompt, CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(40), ct);
        var inputTokens = Math.Max(5, prompt.Length / 4);
        var outputTokens = 64;
        return new LlmResult(
            Model: "fake-llm-001",
            InputTokens: inputTokens,
            OutputTokens: outputTokens,
            Text: $"[FAKE LLM RESPONSE]\n\nPrompt excerpt: {prompt[..Math.Min(prompt.Length, 160)]}"
        );
    }
}

