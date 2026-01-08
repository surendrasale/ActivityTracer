using System.Diagnostics;

namespace Agent.Observability;

/// <summary>
/// Normalized structured log shape for agent activities.
/// You can ship this to a log backend (Loki/ELK/ADX/ClickHouse) and query by these fields.
/// </summary>
public sealed record AgentLogEvent(
    DateTimeOffset Timestamp,
    string SessionId,
    string Feature,
    string EventType,
    string Status,
    string Level,
    string? UserId,
    string? TenantId,
    string? TraceId,
    string? SpanId,
    double? DurationMs = null,
    object? Arguments = null,
    object? Response = null,
    string? Message = null,
    string? ErrorType = null,
    string? ErrorMessage = null
)
{
    public static AgentLogEvent Create(
        AgentContext ctx,
        string eventType,
        string status,
        string level,
        double? durationMs = null,
        object? arguments = null,
        object? response = null,
        string? message = null,
        Exception? exception = null)
    {
        var a = Activity.Current;
        return new AgentLogEvent(
            Timestamp: DateTimeOffset.UtcNow,
            SessionId: ctx.SessionId,
            Feature: ctx.Feature,
            EventType: eventType,
            Status: status,
            Level: level,
            UserId: ctx.UserId,
            TenantId: ctx.TenantId,
            TraceId: a?.TraceId.ToString(),
            SpanId: a?.SpanId.ToString(),
            DurationMs: durationMs,
            Arguments: arguments,
            Response: response,
            Message: message,
            ErrorType: exception?.GetType().FullName,
            ErrorMessage: exception?.Message
        );
    }
}

