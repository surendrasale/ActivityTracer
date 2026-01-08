using AgentTracing.Core.Models;
using AgentTracing.Decorators.ServiceDecorators;

namespace AgentTracing.Sample.Services;

/// <summary>
/// Sample tool service implementation for demonstration
/// </summary>
public class SampleToolService : IToolService
{
    private readonly ILogger<SampleToolService> _logger;
    private readonly Dictionary<string, Func<Dictionary<string, object>, Task<object>>> _tools;

    public SampleToolService(ILogger<SampleToolService> logger)
    {
        _logger = logger;
        _tools = InitializeTools();
    }

    private Dictionary<string, Func<Dictionary<string, object>, Task<object>>> InitializeTools()
    {
        return new Dictionary<string, Func<Dictionary<string, object>, Task<object>>>
        {
            ["calculator"] = CalculatorTool,
            ["weather"] = WeatherTool,
            ["search"] = SearchTool,
            ["datetime"] = DateTimeTool,
            ["translator"] = TranslatorTool
        };
    }

    public async Task<ToolResult> ExecuteToolAsync(ToolRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Executing tool: {ToolName}", request.ToolName);

        if (!_tools.TryGetValue(request.ToolName.ToLowerInvariant(), out var tool))
        {
            return new ToolResult
            {
                IsSuccess = false,
                ErrorMessage = $"Tool '{request.ToolName}' not found",
                AttemptCount = 1
            };
        }

        try
        {
            // Simulate some processing time
            await Task.Delay(Random.Shared.Next(100, 500), cancellationToken);

            var output = await tool(request.Parameters);

            return new ToolResult
            {
                IsSuccess = true,
                Output = output,
                RawOutput = output?.ToString(),
                AttemptCount = 1
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Tool execution failed: {ToolName}", request.ToolName);
            return new ToolResult
            {
                IsSuccess = false,
                ErrorMessage = ex.Message,
                AttemptCount = 1
            };
        }
    }

    public IReadOnlyList<ToolDefinition> GetAvailableTools()
    {
        return new List<ToolDefinition>
        {
            new()
            {
                Name = "calculator",
                Description = "Performs mathematical calculations",
                Type = ToolType.Function,
                ParameterSchema = @"{""type"":""object"",""properties"":{""expression"":{""type"":""string""}}}"
            },
            new()
            {
                Name = "weather",
                Description = "Gets weather information for a location",
                Type = ToolType.Api,
                ParameterSchema = @"{""type"":""object"",""properties"":{""location"":{""type"":""string""}}}"
            },
            new()
            {
                Name = "search",
                Description = "Searches the web for information",
                Type = ToolType.WebSearch,
                ParameterSchema = @"{""type"":""object"",""properties"":{""query"":{""type"":""string""}}}"
            },
            new()
            {
                Name = "datetime",
                Description = "Gets current date and time information",
                Type = ToolType.Function,
                ParameterSchema = @"{""type"":""object"",""properties"":{""timezone"":{""type"":""string""}}}"
            },
            new()
            {
                Name = "translator",
                Description = "Translates text between languages",
                Type = ToolType.Api,
                ParameterSchema = @"{""type"":""object"",""properties"":{""text"":{""type"":""string""},""targetLanguage"":{""type"":""string""}}}"
            }
        };
    }

    private Task<object> CalculatorTool(Dictionary<string, object> parameters)
    {
        var expression = parameters.TryGetValue("expression", out var expr) 
            ? expr?.ToString() ?? "0" 
            : "0";

        // Simple evaluation (in production, use a proper expression parser)
        var result = expression switch
        {
            var e when e.Contains('+') => EvaluateSimple(e, '+'),
            var e when e.Contains('-') => EvaluateSimple(e, '-'),
            var e when e.Contains('*') => EvaluateSimple(e, '*'),
            var e when e.Contains('/') => EvaluateSimple(e, '/'),
            _ => double.TryParse(expression, out var num) ? num : 0
        };

        return Task.FromResult<object>(new { expression, result });
    }

    private static double EvaluateSimple(string expression, char op)
    {
        var parts = expression.Split(op);
        if (parts.Length != 2) return 0;
        
        if (!double.TryParse(parts[0].Trim(), out var a)) return 0;
        if (!double.TryParse(parts[1].Trim(), out var b)) return 0;

        return op switch
        {
            '+' => a + b,
            '-' => a - b,
            '*' => a * b,
            '/' => b != 0 ? a / b : 0,
            _ => 0
        };
    }

    private Task<object> WeatherTool(Dictionary<string, object> parameters)
    {
        var location = parameters.TryGetValue("location", out var loc) 
            ? loc?.ToString() ?? "Unknown" 
            : "Unknown";

        // Simulated weather data
        var conditions = new[] { "Sunny", "Cloudy", "Rainy", "Partly Cloudy", "Clear" };
        var temp = Random.Shared.Next(60, 90);

        return Task.FromResult<object>(new
        {
            location,
            temperature = $"{temp}°F",
            condition = conditions[Random.Shared.Next(conditions.Length)],
            humidity = $"{Random.Shared.Next(30, 80)}%"
        });
    }

    private Task<object> SearchTool(Dictionary<string, object> parameters)
    {
        var query = parameters.TryGetValue("query", out var q) 
            ? q?.ToString() ?? "" 
            : "";

        // Simulated search results
        return Task.FromResult<object>(new
        {
            query,
            results = new[]
            {
                new { title = $"Result 1 for: {query}", snippet = "This is a sample search result..." },
                new { title = $"Result 2 for: {query}", snippet = "Another relevant result..." },
                new { title = $"Result 3 for: {query}", snippet = "More information about your query..." }
            }
        });
    }

    private Task<object> DateTimeTool(Dictionary<string, object> parameters)
    {
        var timezone = parameters.TryGetValue("timezone", out var tz) 
            ? tz?.ToString() ?? "UTC" 
            : "UTC";

        var now = DateTime.UtcNow;

        return Task.FromResult<object>(new
        {
            timezone,
            datetime = now.ToString("yyyy-MM-dd HH:mm:ss"),
            date = now.ToString("yyyy-MM-dd"),
            time = now.ToString("HH:mm:ss"),
            dayOfWeek = now.DayOfWeek.ToString()
        });
    }

    private Task<object> TranslatorTool(Dictionary<string, object> parameters)
    {
        var text = parameters.TryGetValue("text", out var t) 
            ? t?.ToString() ?? "" 
            : "";
        var targetLanguage = parameters.TryGetValue("targetLanguage", out var tl) 
            ? tl?.ToString() ?? "Spanish" 
            : "Spanish";

        // Simulated translation (in production, call a real translation API)
        return Task.FromResult<object>(new
        {
            originalText = text,
            targetLanguage,
            translatedText = $"[Translated to {targetLanguage}]: {text}"
        });
    }
}
