using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using Castle.DynamicProxy;
using Microsoft.Extensions.Logging;
using System.Reflection;

namespace AgentTracing.Decorators;

/// <summary>
/// Dynamic proxy interceptor that adds tracing to any service
/// Uses Castle.DynamicProxy for AOP-style tracing
/// </summary>
public class TracingInterceptor : IInterceptor
{
    private readonly IAgentTracer _tracer;
    private readonly ILogger _logger;
    private readonly TracingInterceptorOptions _options;

    public TracingInterceptor(
        IAgentTracer tracer,
        ILogger<TracingInterceptor> logger,
        TracingInterceptorOptions? options = null)
    {
        _tracer = tracer;
        _logger = logger;
        _options = options ?? new TracingInterceptorOptions();
    }

    public void Intercept(IInvocation invocation)
    {
        var method = invocation.Method;
        var activityType = DetermineActivityType(method);
        var activityName = $"{invocation.TargetType?.Name ?? "Unknown"}.{method.Name}";

        // Check if method should be excluded
        if (ShouldExclude(method))
        {
            invocation.Proceed();
            return;
        }

        using var scope = _tracer.StartActivity(activityType, activityName);

        // Capture arguments if configured
        if (_options.CaptureArguments)
        {
            var args = CaptureArguments(invocation);
            scope.SetArguments(args);
        }

        try
        {
            invocation.Proceed();

            // Handle async methods
            if (IsAsyncMethod(method))
            {
                var returnType = method.ReturnType;

                if (returnType == typeof(Task))
                {
                    invocation.ReturnValue = HandleAsyncVoid((Task)invocation.ReturnValue, scope);
                }
                else if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
                {
                    var resultType = returnType.GetGenericArguments()[0];
                    var handleMethod = typeof(TracingInterceptor)
                        .GetMethod(nameof(HandleAsyncWithResult), BindingFlags.NonPublic | BindingFlags.Instance)!
                        .MakeGenericMethod(resultType);

                    invocation.ReturnValue = handleMethod.Invoke(this, new object[] { invocation.ReturnValue, scope })!;
                }
                else if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(ValueTask<>))
                {
                    var resultType = returnType.GetGenericArguments()[0];
                    var handleMethod = typeof(TracingInterceptor)
                        .GetMethod(nameof(HandleValueTaskWithResult), BindingFlags.NonPublic | BindingFlags.Instance)!
                        .MakeGenericMethod(resultType);

                    invocation.ReturnValue = handleMethod.Invoke(this, new object[] { invocation.ReturnValue, scope })!;
                }
            }
            else
            {
                // Sync method - capture return value
                if (_options.CaptureReturnValue && invocation.ReturnValue != null)
                {
                    scope.SetResponse(CaptureReturnValue(invocation.ReturnValue));
                }
                scope.Complete();
            }
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            throw;
        }
    }

    private async Task HandleAsyncVoid(Task task, IAgentActivityScope scope)
    {
        try
        {
            await task;
            scope.Complete();
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            throw;
        }
    }

    private async Task<T> HandleAsyncWithResult<T>(Task<T> task, IAgentActivityScope scope)
    {
        try
        {
            var result = await task;
            if (_options.CaptureReturnValue && result != null)
            {
                scope.SetResponse(CaptureReturnValue(result));
            }
            scope.Complete();
            return result;
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            throw;
        }
    }

    private async ValueTask<T> HandleValueTaskWithResult<T>(ValueTask<T> task, IAgentActivityScope scope)
    {
        try
        {
            var result = await task;
            if (_options.CaptureReturnValue && result != null)
            {
                scope.SetResponse(CaptureReturnValue(result));
            }
            scope.Complete();
            return result;
        }
        catch (Exception ex)
        {
            scope.Fail(ex);
            throw;
        }
    }

    private ActivityType DetermineActivityType(MethodInfo method)
    {
        // Check for attribute
        var attr = method.GetCustomAttribute<TracedActivityAttribute>();
        if (attr != null)
        {
            return attr.ActivityType;
        }

        // Infer from method name
        var name = method.Name.ToLowerInvariant();

        if (name.Contains("generate") && (name.Contains("llm") || name.Contains("completion") || name.Contains("chat")))
            return ActivityType.LLMGeneration;

        if (name.Contains("embed"))
            return ActivityType.EmbeddingGeneration;

        if (name.Contains("retrieve") || name.Contains("search") || name.Contains("query"))
        {
            if (name.Contains("memory") || name.Contains("message"))
                return ActivityType.MemoryRetrieve;
            if (name.Contains("document") || name.Contains("knowledge"))
                return ActivityType.DocumentRetrieval;
            return ActivityType.KnowledgeBaseQuery;
        }

        if (name.Contains("tool") || name.Contains("execute") || name.Contains("invoke"))
            return ActivityType.ToolCalling;

        if (name.Contains("store") || name.Contains("save") || name.Contains("add"))
            return ActivityType.MemoryStore;

        return ActivityType.Custom;
    }

    private bool ShouldExclude(MethodInfo method)
    {
        // Check for exclusion attribute
        if (method.GetCustomAttribute<ExcludeFromTracingAttribute>() != null)
            return true;

        // Check exclusion patterns
        var fullName = $"{method.DeclaringType?.Name}.{method.Name}";
        return _options.ExcludedMethods.Any(pattern =>
            fullName.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsAsyncMethod(MethodInfo method)
    {
        return typeof(Task).IsAssignableFrom(method.ReturnType) ||
               (method.ReturnType.IsGenericType &&
                method.ReturnType.GetGenericTypeDefinition() == typeof(ValueTask<>));
    }

    private object CaptureArguments(IInvocation invocation)
    {
        var parameters = invocation.Method.GetParameters();
        var args = new Dictionary<string, object?>();

        for (int i = 0; i < parameters.Length; i++)
        {
            var param = parameters[i];
            var value = invocation.Arguments[i];

            // Check if parameter should be redacted
            if (param.GetCustomAttribute<RedactedAttribute>() != null ||
                _options.RedactedParameters.Contains(param.Name!, StringComparer.OrdinalIgnoreCase))
            {
                args[param.Name!] = "[REDACTED]";
            }
            else if (_options.MaxArgumentLength > 0 && value is string strValue && strValue.Length > _options.MaxArgumentLength)
            {
                args[param.Name!] = strValue[.._options.MaxArgumentLength] + "...";
            }
            else
            {
                args[param.Name!] = value;
            }
        }

        return args;
    }

    private object CaptureReturnValue(object value)
    {
        if (value is string strValue && _options.MaxReturnValueLength > 0 && strValue.Length > _options.MaxReturnValueLength)
        {
            return strValue[.._options.MaxReturnValueLength] + "...";
        }

        return value;
    }
}

/// <summary>
/// Options for the tracing interceptor
/// </summary>
public class TracingInterceptorOptions
{
    /// <summary>
    /// Whether to capture method arguments
    /// </summary>
    public bool CaptureArguments { get; set; } = true;

    /// <summary>
    /// Whether to capture return values
    /// </summary>
    public bool CaptureReturnValue { get; set; } = true;

    /// <summary>
    /// Maximum length for string arguments (0 = no limit)
    /// </summary>
    public int MaxArgumentLength { get; set; } = 1000;

    /// <summary>
    /// Maximum length for string return values (0 = no limit)
    /// </summary>
    public int MaxReturnValueLength { get; set; } = 1000;

    /// <summary>
    /// Parameter names to redact
    /// </summary>
    public HashSet<string> RedactedParameters { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "secret", "token", "apiKey", "connectionString"
    };

    /// <summary>
    /// Method patterns to exclude from tracing
    /// </summary>
    public HashSet<string> ExcludedMethods { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "ToString", "GetHashCode", "Equals", "Dispose"
    };
}

/// <summary>
/// Attribute to specify the activity type for a method
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public class TracedActivityAttribute : Attribute
{
    public ActivityType ActivityType { get; }
    public string? Name { get; set; }

    public TracedActivityAttribute(ActivityType activityType)
    {
        ActivityType = activityType;
    }
}

/// <summary>
/// Attribute to exclude a method from tracing
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public class ExcludeFromTracingAttribute : Attribute
{
}

/// <summary>
/// Attribute to redact a parameter from tracing
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public class RedactedAttribute : Attribute
{
}
