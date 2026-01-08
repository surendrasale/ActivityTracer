namespace Agent.SampleApi.Agent;

public sealed class FakeToolRunner : IToolRunner
{
    public async Task<ToolResult> RunAsync(ToolCall call, CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(25), ct);

        if (string.Equals(call.Name, "weather.lookup", StringComparison.OrdinalIgnoreCase))
        {
            var city = call.Arguments.TryGetValue("city", out var c) ? (c?.ToString() ?? "unknown") : "unknown";
            return new ToolResult(call.Name, $"Weather for {city}: 26C, clear skies.");
        }

        return new ToolResult(call.Name, "Unknown tool.");
    }
}

