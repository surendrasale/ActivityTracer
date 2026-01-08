using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Extensions;
using AgentTracing.Core.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace AgentTracing.AspNetCore.Middleware;

/// <summary>
/// Middleware that automatically traces agent requests
/// </summary>
public class AgentTracingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AgentTracingMiddleware> _logger;
    private readonly AgentTracingMiddlewareOptions _options;
    private readonly JsonSerializerOptions _jsonOptions;

    public AgentTracingMiddleware(
        RequestDelegate next,
        ILogger<AgentTracingMiddleware> logger,
        IOptions<AgentTracingMiddlewareOptions> options)
    {
        _next = next;
        _logger = logger;
        _options = options.Value;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    public async Task InvokeAsync(HttpContext context, IAgentTracer tracer)
    {
        // Skip if path is excluded
        if (ShouldSkip(context))
        {
            await _next(context);
            return;
        }

        // Extract or create trace context
        var sessionId = ExtractSessionId(context);
        var feature = DetermineFeature(context);
        var userContext = ExtractUserContext(context);
        var userInput = await ExtractUserInput(context);

        // Start trace
        using var traceScope = tracer.StartTrace(sessionId, feature, userInput, userContext);

        // Add request tags
        traceScope.AddTag("http.method", context.Request.Method);
        traceScope.AddTag("http.path", context.Request.Path);
        traceScope.AddTag("http.host", context.Request.Host.ToString());

        if (context.Request.Headers.TryGetValue("User-Agent", out var userAgent))
        {
            traceScope.AddTag("http.user_agent", userAgent.ToString());
        }

        // Add trace headers to response
        context.Response.Headers["X-Trace-Id"] = traceScope.TraceId;
        context.Response.Headers["X-Span-Id"] = traceScope.SpanId;

        var sw = Stopwatch.StartNew();

        try
        {
            // Capture response if configured
            if (_options.CaptureResponse)
            {
                var originalBodyStream = context.Response.Body;
                using var responseBody = new MemoryStream();
                context.Response.Body = responseBody;

                await _next(context);

                // Read response
                responseBody.Seek(0, SeekOrigin.Begin);
                var responseText = await new StreamReader(responseBody).ReadToEndAsync();
                responseBody.Seek(0, SeekOrigin.Begin);

                // Copy to original stream
                await responseBody.CopyToAsync(originalBodyStream);
                context.Response.Body = originalBodyStream;

                // Record response
                if (!string.IsNullOrEmpty(responseText) && responseText.Length <= _options.MaxResponseLength)
                {
                    traceScope.SetResponse(new { body = responseText });
                }
            }
            else
            {
                await _next(context);
            }

            sw.Stop();

            traceScope.AddTag("http.status_code", context.Response.StatusCode.ToString());
            traceScope.AddMetric("http.duration_ms", sw.ElapsedMilliseconds);

            if (context.Response.StatusCode >= 400)
            {
                traceScope.Fail($"HTTP {context.Response.StatusCode}", context.Response.StatusCode.ToString());
            }
            else
            {
                traceScope.Complete();
            }
        }
        catch (Exception ex)
        {
            sw.Stop();
            traceScope.AddMetric("http.duration_ms", sw.ElapsedMilliseconds);
            traceScope.AddTag("http.status_code", "500");
            traceScope.Fail(ex);

            _logger.LogError(ex, "Request failed: {Path}", context.Request.Path);
            throw;
        }
    }

    private bool ShouldSkip(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;

        // Skip excluded paths
        foreach (var excludedPath in _options.ExcludedPaths)
        {
            if (path.StartsWith(excludedPath, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        // Only trace agent paths if configured
        if (_options.OnlyTraceAgentPaths)
        {
            foreach (var agentPath in _options.AgentPaths)
            {
                if (path.StartsWith(agentPath, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            return true;
        }

        return false;
    }

    private string ExtractSessionId(HttpContext context)
    {
        // Try header first
        if (context.Request.Headers.TryGetValue(_options.SessionIdHeader, out var sessionIdHeader))
        {
            return sessionIdHeader.ToString();
        }

        // Try query string
        if (context.Request.Query.TryGetValue("sessionId", out var sessionIdQuery))
        {
            return sessionIdQuery.ToString();
        }

        // Try cookie
        if (context.Request.Cookies.TryGetValue(_options.SessionIdCookie, out var sessionIdCookie))
        {
            return sessionIdCookie;
        }

        // Generate new session ID
        return Guid.NewGuid().ToString();
    }

    private FeatureType DetermineFeature(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;

        // Try header
        if (context.Request.Headers.TryGetValue(_options.FeatureTypeHeader, out var featureHeader))
        {
            if (Enum.TryParse<FeatureType>(featureHeader.ToString(), true, out var feature))
            {
                return feature;
            }
        }

        // Infer from path
        if (path.Contains("agent"))
            return FeatureType.Agent;
        if (path.Contains("copilot"))
            return FeatureType.Copilot;
        if (path.Contains("chat"))
            return FeatureType.Chat;
        if (path.Contains("workflow"))
            return FeatureType.Workflow;

        return _options.DefaultFeatureType;
    }

    private UserContext? ExtractUserContext(HttpContext context)
    {
        var user = context.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var userContext = new UserContext
        {
            UserId = user.FindFirst(_options.UserIdClaimType)?.Value ?? 
                     user.FindFirst("sub")?.Value ??
                     user.Identity.Name ?? 
                     "anonymous"
        };

        // Extract tenant ID
        var tenantClaim = user.FindFirst(_options.TenantIdClaimType);
        if (tenantClaim != null)
        {
            userContext.TenantId = tenantClaim.Value;
        }

        // Extract organization ID
        var orgClaim = user.FindFirst(_options.OrganizationIdClaimType);
        if (orgClaim != null)
        {
            userContext.OrganizationId = orgClaim.Value;
        }

        // Extract roles
        var roleClaims = user.FindAll(_options.RoleClaimType);
        userContext.Roles = roleClaims.Select(c => c.Value).ToList();

        // IP address
        if (_options.CaptureIpAddress)
        {
            userContext.IpAddress = context.Connection.RemoteIpAddress?.ToString();
        }

        // User agent
        if (context.Request.Headers.TryGetValue("User-Agent", out var userAgent))
        {
            userContext.UserAgent = userAgent.ToString();
        }

        return userContext;
    }

    private async Task<string?> ExtractUserInput(HttpContext context)
    {
        if (!_options.CaptureRequestBody)
        {
            return null;
        }

        if (context.Request.ContentLength == null || context.Request.ContentLength == 0)
        {
            return null;
        }

        if (context.Request.ContentLength > _options.MaxRequestBodyLength)
        {
            return "[Request body too large]";
        }

        context.Request.EnableBuffering();

        try
        {
            using var reader = new StreamReader(
                context.Request.Body,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: false,
                bufferSize: 1024,
                leaveOpen: true);

            var body = await reader.ReadToEndAsync();
            context.Request.Body.Position = 0;

            // Try to extract message/input from common JSON formats
            try
            {
                var json = JsonDocument.Parse(body);
                
                // Try common field names
                if (json.RootElement.TryGetProperty("message", out var message))
                    return message.GetString();
                if (json.RootElement.TryGetProperty("input", out var input))
                    return input.GetString();
                if (json.RootElement.TryGetProperty("query", out var query))
                    return query.GetString();
                if (json.RootElement.TryGetProperty("prompt", out var prompt))
                    return prompt.GetString();
                if (json.RootElement.TryGetProperty("content", out var content))
                    return content.GetString();
            }
            catch
            {
                // Not JSON or parsing failed
            }

            return body.Length > _options.MaxUserInputLength 
                ? body[.._options.MaxUserInputLength] + "..." 
                : body;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read request body");
            return null;
        }
    }
}

/// <summary>
/// Options for the agent tracing middleware
/// </summary>
public class AgentTracingMiddlewareOptions
{
    /// <summary>
    /// Paths to exclude from tracing
    /// </summary>
    public HashSet<string> ExcludedPaths { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "/health",
        "/healthz",
        "/ready",
        "/metrics",
        "/swagger",
        "/favicon.ico"
    };

    /// <summary>
    /// If true, only trace requests to agent paths
    /// </summary>
    public bool OnlyTraceAgentPaths { get; set; } = false;

    /// <summary>
    /// Paths that are considered agent endpoints
    /// </summary>
    public HashSet<string> AgentPaths { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/agent",
        "/api/copilot",
        "/api/chat",
        "/api/workflow"
    };

    /// <summary>
    /// Header name for session ID
    /// </summary>
    public string SessionIdHeader { get; set; } = "X-Session-Id";

    /// <summary>
    /// Cookie name for session ID
    /// </summary>
    public string SessionIdCookie { get; set; } = "agent_session_id";

    /// <summary>
    /// Header name for feature type
    /// </summary>
    public string FeatureTypeHeader { get; set; } = "X-Feature-Type";

    /// <summary>
    /// Default feature type when not specified
    /// </summary>
    public FeatureType DefaultFeatureType { get; set; } = FeatureType.Agent;

    /// <summary>
    /// Claim type for user ID
    /// </summary>
    public string UserIdClaimType { get; set; } = "sub";

    /// <summary>
    /// Claim type for tenant ID
    /// </summary>
    public string TenantIdClaimType { get; set; } = "tenant_id";

    /// <summary>
    /// Claim type for organization ID
    /// </summary>
    public string OrganizationIdClaimType { get; set; } = "org_id";

    /// <summary>
    /// Claim type for roles
    /// </summary>
    public string RoleClaimType { get; set; } = "role";

    /// <summary>
    /// Whether to capture IP address
    /// </summary>
    public bool CaptureIpAddress { get; set; } = true;

    /// <summary>
    /// Whether to capture request body
    /// </summary>
    public bool CaptureRequestBody { get; set; } = true;

    /// <summary>
    /// Maximum request body length to capture
    /// </summary>
    public int MaxRequestBodyLength { get; set; } = 10000;

    /// <summary>
    /// Maximum user input length to store
    /// </summary>
    public int MaxUserInputLength { get; set; } = 2000;

    /// <summary>
    /// Whether to capture response body
    /// </summary>
    public bool CaptureResponse { get; set; } = false;

    /// <summary>
    /// Maximum response length to capture
    /// </summary>
    public int MaxResponseLength { get; set; } = 5000;
}
