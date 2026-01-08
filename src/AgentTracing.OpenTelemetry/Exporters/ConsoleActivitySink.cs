using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AgentTracing.OpenTelemetry.Exporters;

/// <summary>
/// Activity sink that writes to console (useful for development/debugging)
/// </summary>
public class ConsoleActivitySink : ActivitySinkBase
{
    private readonly ILogger<ConsoleActivitySink> _logger;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly bool _useStructuredOutput;

    public ConsoleActivitySink(ILogger<ConsoleActivitySink> logger, bool useStructuredOutput = false)
    {
        _logger = logger;
        _useStructuredOutput = useStructuredOutput;
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter() }
        };
    }

    protected override Task ProcessActivityStarted(AgentActivity activity, CancellationToken cancellationToken)
    {
        if (_useStructuredOutput)
        {
            WriteStructuredLog("ActivityStarted", activity);
        }
        else
        {
            WriteFormattedLog(activity, "STARTED");
        }

        return Task.CompletedTask;
    }

    protected override Task ProcessActivityCompleted(AgentActivity activity, CancellationToken cancellationToken)
    {
        if (_useStructuredOutput)
        {
            WriteStructuredLog("ActivityCompleted", activity);
        }
        else
        {
            WriteFormattedLog(activity, "COMPLETED");
        }

        return Task.CompletedTask;
    }

    protected override Task ProcessTraceCompleted(AgentTrace trace, CancellationToken cancellationToken)
    {
        if (_useStructuredOutput)
        {
            var json = JsonSerializer.Serialize(new
            {
                EventType = "TraceCompleted",
                Timestamp = DateTimeOffset.UtcNow,
                Trace = trace
            }, _jsonOptions);

            Console.WriteLine(json);
        }
        else
        {
            Console.WriteLine();
            Console.WriteLine("═══════════════════════════════════════════════════════════════════");
            Console.WriteLine($"  TRACE COMPLETED: {trace.TraceId}");
            Console.WriteLine("═══════════════════════════════════════════════════════════════════");
            Console.WriteLine($"  Session:    {trace.SessionId}");
            Console.WriteLine($"  Feature:    {trace.Feature}");
            Console.WriteLine($"  Status:     {trace.Status}");
            Console.WriteLine($"  Duration:   {trace.TotalDurationMs}ms");
            Console.WriteLine($"  Activities: {trace.Activities.Count}");

            if (trace.Summary != null)
            {
                Console.WriteLine();
                Console.WriteLine("  Summary:");
                Console.WriteLine($"    - LLM Operations: {trace.Summary.LLMOperationCount}");
                Console.WriteLine($"    - Tool Executions: {trace.Summary.ToolExecutionCount}");
                Console.WriteLine($"    - KB Queries: {trace.Summary.KnowledgeBaseQueryCount}");
                Console.WriteLine($"    - Total Tokens: {trace.Summary.TotalTokensUsed}");
                Console.WriteLine($"    - Estimated Cost: ${trace.Summary.EstimatedCostUsd:F4}");
            }

            if (trace.Error != null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine();
                Console.WriteLine($"  Error: {trace.Error.Message}");
                Console.ResetColor();
            }

            Console.WriteLine("═══════════════════════════════════════════════════════════════════");
            Console.WriteLine();
        }

        return Task.CompletedTask;
    }

    private void WriteFormattedLog(AgentActivity activity, string phase)
    {
        var color = GetColorForLevel(activity.Level);
        var statusIcon = GetStatusIcon(activity.Status);
        var indent = string.IsNullOrEmpty(activity.ParentSpanId) ? "" : "  ";

        Console.ForegroundColor = color;
        Console.Write($"[{activity.StartTime:HH:mm:ss.fff}] ");
        Console.ResetColor();

        Console.Write($"{indent}{statusIcon} ");

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.Write($"[{activity.EventType}] ");
        Console.ResetColor();

        Console.WriteLine(activity.Name);

        // Additional details on completion
        if (phase == "COMPLETED")
        {
            if (activity.DurationMs.HasValue)
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine($"{indent}    Duration: {activity.DurationMs}ms");
                Console.ResetColor();
            }

            if (activity.Status == ActivityStatus.Error && activity.Error != null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"{indent}    Error: {activity.Error.Message}");
                Console.ResetColor();
            }

            // Show key metrics
            foreach (var metric in activity.Metrics.Take(3))
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine($"{indent}    {metric.Key}: {metric.Value}");
                Console.ResetColor();
            }
        }
    }

    private void WriteStructuredLog(string eventType, AgentActivity activity)
    {
        var logEntry = new
        {
            EventType = eventType,
            Timestamp = DateTimeOffset.UtcNow,
            Activity = new
            {
                activity.Id,
                activity.TraceId,
                activity.SpanId,
                activity.ParentSpanId,
                activity.SessionId,
                activity.Feature,
                activity.EventType,
                activity.Name,
                activity.Status,
                activity.Level,
                activity.StartTime,
                activity.EndTime,
                activity.DurationMs,
                activity.Tags,
                activity.Metrics,
                Error = activity.Error?.Message
            }
        };

        var json = JsonSerializer.Serialize(logEntry, _jsonOptions);
        Console.WriteLine(json);
    }

    private static ConsoleColor GetColorForLevel(ActivityLevel level)
    {
        return level switch
        {
            ActivityLevel.Trace => ConsoleColor.DarkGray,
            ActivityLevel.Debug => ConsoleColor.Gray,
            ActivityLevel.Info => ConsoleColor.White,
            ActivityLevel.Warning => ConsoleColor.Yellow,
            ActivityLevel.Error => ConsoleColor.Red,
            ActivityLevel.Critical => ConsoleColor.DarkRed,
            _ => ConsoleColor.White
        };
    }

    private static string GetStatusIcon(ActivityStatus status)
    {
        return status switch
        {
            ActivityStatus.Pending => "⏳",
            ActivityStatus.InProgress => "▶️",
            ActivityStatus.Success => "✅",
            ActivityStatus.Error => "❌",
            ActivityStatus.Cancelled => "⚪",
            ActivityStatus.Timeout => "⏱️",
            ActivityStatus.Retrying => "🔄",
            _ => "•"
        };
    }
}
