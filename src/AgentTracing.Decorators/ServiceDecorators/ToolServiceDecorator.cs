using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using Microsoft.Extensions.Logging;

namespace AgentTracing.Decorators.ServiceDecorators;

/// <summary>
/// Interface for tool execution services
/// </summary>
public interface IToolService
{
    Task<ToolResult> ExecuteToolAsync(ToolRequest request, CancellationToken cancellationToken = default);
    IReadOnlyList<ToolDefinition> GetAvailableTools();
}

/// <summary>
/// Tool execution request
/// </summary>
public class ToolRequest
{
    public string ToolName { get; set; } = string.Empty;
    public ToolType ToolType { get; set; }
    public Dictionary<string, object> Parameters { get; set; } = new();
    public string? RawInput { get; set; }
    public int MaxRetries { get; set; } = 3;
    public TimeSpan? Timeout { get; set; }
}

/// <summary>
/// Tool execution result
/// </summary>
public class ToolResult
{
    public bool IsSuccess { get; set; }
    public object? Output { get; set; }
    public string? RawOutput { get; set; }
    public string? ErrorMessage { get; set; }
    public int AttemptCount { get; set; }
}

/// <summary>
/// Decorator that adds tracing to tool execution services
/// </summary>
public class TracedToolService : IToolService
{
    private readonly IToolService _inner;
    private readonly IAgentTracer _tracer;
    private readonly ILogger<TracedToolService> _logger;
    private readonly ToolTracingOptions _options;

    public TracedToolService(
        IToolService inner,
        IAgentTracer tracer,
        ILogger<TracedToolService> logger,
        ToolTracingOptions? options = null)
    {
        _inner = inner;
        _tracer = tracer;
        _logger = logger;
        _options = options ?? new ToolTracingOptions();
    }

    public async Task<ToolResult> ExecuteToolAsync(ToolRequest request, CancellationToken cancellationToken = default)
    {
        var info = new ToolExecutionInfo
        {
            ToolName = request.ToolName,
            ToolType = request.ToolType,
            MaxIterations = request.MaxRetries,
            Parameters = _options.CaptureParameters ? request.Parameters : new Dictionary<string, object>(),
            RawInput = _options.CaptureRawInput ? request.RawInput : null
        };

        using var scope = _tracer.RecordToolExecution(info);

        // Record thinking phase
        using (var thinkingScope = scope.StartChild(ActivityType.ToolThinking, $"Tool.Think.{request.ToolName}"))
        {
            thinkingScope.AddTag("tool.name", request.ToolName);
            thinkingScope.Complete();
        }

        // Record tool selection
        using (var selectionScope = scope.StartChild(ActivityType.ToolSelection, $"Tool.Select.{request.ToolName}"))
        {
            selectionScope.AddTag("tool.name", request.ToolName);
            selectionScope.AddTag("tool.type", request.ToolType.ToString());
            selectionScope.Complete();
        }

        var attemptCount = 0;
        Exception? lastException = null;

        while (attemptCount < request.MaxRetries)
        {
            attemptCount++;

            using var iterationScope = scope.StartChild(
                ActivityType.ToolIteration, 
                $"Tool.Iteration.{attemptCount}");
            
            iterationScope.AddMetric("tool.iteration", attemptCount);

            try
            {
                var startTime = DateTimeOffset.UtcNow;
                var result = await ExecuteWithTimeoutAsync(request, cancellationToken);
                var endTime = DateTimeOffset.UtcNow;

                var duration = (long)(endTime - startTime).TotalMilliseconds;

                iterationScope.AddMetric("tool.duration_ms", duration);
                iterationScope.AddTag("tool.success", result.IsSuccess.ToString());

                if (result.IsSuccess)
                {
                    // Record output capture
                    using (var outputScope = scope.StartChild(
                        ActivityType.ToolOutputCapture, 
                        $"Tool.Output.{request.ToolName}"))
                    {
                        if (_options.CaptureOutput && result.RawOutput != null)
                        {
                            var output = result.RawOutput.Length > _options.MaxOutputLength
                                ? result.RawOutput[.._options.MaxOutputLength] + "..."
                                : result.RawOutput;
                            outputScope.SetResponse(output);
                        }
                        outputScope.Complete();
                    }

                    iterationScope.Complete();
                    scope.AddMetric("tool.total_attempts", attemptCount);
                    scope.AddMetric("tool.duration_ms", duration);
                    scope.AddTag("tool.status", "Success");

                    scope.SetResponse(new
                    {
                        success = true,
                        attempts = attemptCount,
                        durationMs = duration
                    });

                    scope.Complete();
                    return result;
                }
                else
                {
                    iterationScope.Fail(result.ErrorMessage ?? "Tool execution failed");
                    lastException = new Exception(result.ErrorMessage);
                }
            }
            catch (Exception ex)
            {
                lastException = ex;
                iterationScope.Fail(ex);

                if (attemptCount < request.MaxRetries)
                {
                    _logger.LogWarning(ex, 
                        "Tool {ToolName} execution attempt {Attempt} failed, retrying...",
                        request.ToolName, attemptCount);
                    
                    // Add small delay before retry
                    await Task.Delay(100 * attemptCount, cancellationToken);
                }
            }
        }

        // All attempts failed
        scope.AddMetric("tool.total_attempts", attemptCount);
        scope.AddTag("tool.status", "Failed");
        scope.Fail(lastException ?? new Exception("Tool execution failed after all retries"));

        _logger.LogError(lastException, 
            "Tool {ToolName} failed after {Attempts} attempts", 
            request.ToolName, attemptCount);

        return new ToolResult
        {
            IsSuccess = false,
            ErrorMessage = lastException?.Message,
            AttemptCount = attemptCount
        };
    }

    private async Task<ToolResult> ExecuteWithTimeoutAsync(ToolRequest request, CancellationToken cancellationToken)
    {
        if (request.Timeout.HasValue)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(request.Timeout.Value);

            try
            {
                return await _inner.ExecuteToolAsync(request, cts.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new ToolResult
                {
                    IsSuccess = false,
                    ErrorMessage = $"Tool execution timed out after {request.Timeout.Value.TotalSeconds}s"
                };
            }
        }

        return await _inner.ExecuteToolAsync(request, cancellationToken);
    }

    public IReadOnlyList<ToolDefinition> GetAvailableTools()
    {
        return _inner.GetAvailableTools();
    }
}

/// <summary>
/// Options for tool tracing
/// </summary>
public class ToolTracingOptions
{
    public bool CaptureParameters { get; set; } = true;
    public bool CaptureOutput { get; set; } = true;
    public bool CaptureRawInput { get; set; } = false;
    public int MaxOutputLength { get; set; } = 5000;
}
