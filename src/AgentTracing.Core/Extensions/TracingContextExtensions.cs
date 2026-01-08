using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;

namespace AgentTracing.Core.Extensions;

/// <summary>
/// Extension methods for tracing context propagation
/// </summary>
public static class TracingContextExtensions
{
    private static readonly AsyncLocal<TraceContext?> _currentContext = new();

    /// <summary>
    /// Gets the current trace context from async local storage
    /// </summary>
    public static TraceContext? GetCurrentContext()
    {
        return _currentContext.Value;
    }

    /// <summary>
    /// Sets the current trace context in async local storage
    /// </summary>
    public static void SetCurrentContext(TraceContext? context)
    {
        _currentContext.Value = context;
    }

    /// <summary>
    /// Creates a new trace context
    /// </summary>
    public static TraceContext CreateNewContext(
        string sessionId,
        FeatureType feature,
        UserContext? userContext = null)
    {
        var context = new TraceContext
        {
            TraceId = GenerateTraceId(),
            SpanId = GenerateSpanId(),
            SessionId = sessionId,
            Feature = feature,
            UserContext = userContext
        };

        SetCurrentContext(context);
        return context;
    }

    /// <summary>
    /// Creates a child context from the current context
    /// </summary>
    public static TraceContext? CreateChildContext()
    {
        var current = GetCurrentContext();
        if (current == null) return null;

        var child = current.CreateChild(GenerateSpanId());
        SetCurrentContext(child);
        return child;
    }

    /// <summary>
    /// Restores the parent context after a child operation completes
    /// </summary>
    public static void RestoreParentContext(TraceContext childContext)
    {
        if (childContext.ParentSpanId != null)
        {
            var current = GetCurrentContext();
            if (current != null)
            {
                // Create a context representing the parent
                SetCurrentContext(new TraceContext
                {
                    TraceId = childContext.TraceId,
                    SpanId = childContext.ParentSpanId,
                    ParentSpanId = null, // We don't know the grandparent
                    SessionId = childContext.SessionId,
                    Feature = childContext.Feature,
                    UserContext = childContext.UserContext,
                    Baggage = childContext.Baggage
                });
            }
        }
    }

    /// <summary>
    /// Executes an action within a new child context
    /// </summary>
    public static T WithChildContext<T>(Func<TraceContext, T> action)
    {
        var child = CreateChildContext();
        if (child == null)
        {
            throw new InvalidOperationException("No current trace context available");
        }

        try
        {
            return action(child);
        }
        finally
        {
            RestoreParentContext(child);
        }
    }

    /// <summary>
    /// Executes an async action within a new child context
    /// </summary>
    public static async Task<T> WithChildContextAsync<T>(Func<TraceContext, Task<T>> action)
    {
        var child = CreateChildContext();
        if (child == null)
        {
            throw new InvalidOperationException("No current trace context available");
        }

        try
        {
            return await action(child);
        }
        finally
        {
            RestoreParentContext(child);
        }
    }

    /// <summary>
    /// Adds a baggage item to the current context
    /// </summary>
    public static void AddBaggage(string key, string value)
    {
        var context = GetCurrentContext();
        if (context != null)
        {
            context.Baggage[key] = value;
        }
    }

    /// <summary>
    /// Gets a baggage item from the current context
    /// </summary>
    public static string? GetBaggage(string key)
    {
        var context = GetCurrentContext();
        return context?.Baggage.TryGetValue(key, out var value) == true ? value : null;
    }

    /// <summary>
    /// Serializes context for propagation across service boundaries
    /// </summary>
    public static Dictionary<string, string> SerializeForPropagation(TraceContext context)
    {
        var headers = new Dictionary<string, string>
        {
            ["traceparent"] = $"00-{context.TraceId}-{context.SpanId}-01",
            ["x-session-id"] = context.SessionId,
            ["x-feature-type"] = context.Feature.ToString()
        };

        if (context.UserContext != null)
        {
            headers["x-user-id"] = context.UserContext.UserId;
            if (context.UserContext.TenantId != null)
                headers["x-tenant-id"] = context.UserContext.TenantId;
        }

        // Add baggage
        if (context.Baggage.Any())
        {
            var baggageValue = string.Join(",", 
                context.Baggage.Select(kvp => $"{kvp.Key}={Uri.EscapeDataString(kvp.Value)}"));
            headers["baggage"] = baggageValue;
        }

        return headers;
    }

    /// <summary>
    /// Deserializes context from propagation headers
    /// </summary>
    public static TraceContext? DeserializeFromPropagation(IDictionary<string, string> headers)
    {
        if (!headers.TryGetValue("traceparent", out var traceparent))
            return null;

        var parts = traceparent.Split('-');
        if (parts.Length < 3)
            return null;

        var context = new TraceContext
        {
            TraceId = parts[1],
            ParentSpanId = parts[2],
            SpanId = GenerateSpanId()
        };

        if (headers.TryGetValue("x-session-id", out var sessionId))
            context.SessionId = sessionId;

        if (headers.TryGetValue("x-feature-type", out var featureType) &&
            Enum.TryParse<FeatureType>(featureType, out var feature))
            context.Feature = feature;

        if (headers.TryGetValue("x-user-id", out var userId))
        {
            context.UserContext = new UserContext { UserId = userId };
            
            if (headers.TryGetValue("x-tenant-id", out var tenantId))
                context.UserContext.TenantId = tenantId;
        }

        // Parse baggage
        if (headers.TryGetValue("baggage", out var baggage))
        {
            foreach (var item in baggage.Split(','))
            {
                var kvp = item.Split('=');
                if (kvp.Length == 2)
                {
                    context.Baggage[kvp[0]] = Uri.UnescapeDataString(kvp[1]);
                }
            }
        }

        return context;
    }

    private static string GenerateTraceId()
    {
        return Guid.NewGuid().ToString("N");
    }

    private static string GenerateSpanId()
    {
        return Guid.NewGuid().ToString("N")[..16];
    }
}
