using System.Diagnostics;
using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using AgentTracing.Core.Extensions;
using AgentTracing.OpenTelemetry.ActivitySources;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AgentTracing.OpenTelemetry;

/// <summary>
/// OpenTelemetry-based implementation of the agent tracer
/// </summary>
public class AgentTracer : IAgentTracer
{
    private readonly ILogger<AgentTracer> _logger;
    private readonly AgentTracingOptions _options;
    private readonly IEnumerable<IActivitySink> _sinks;
    private readonly AsyncLocal<TraceContext?> _currentContext = new();
    private readonly AsyncLocal<Stack<AgentActivityScope>> _scopeStack = new();

    public AgentTracer(
        ILogger<AgentTracer> logger,
        IOptions<AgentTracingOptions> options,
        IEnumerable<IActivitySink> sinks)
    {
        _logger = logger;
        _options = options.Value;
        _sinks = sinks;
    }

    public TraceContext? CurrentContext => _currentContext.Value;

    public string? CurrentTraceId => _currentContext.Value?.TraceId;

    public string? CurrentSpanId => _currentContext.Value?.SpanId;

    private Stack<AgentActivityScope> ScopeStack
    {
        get
        {
            _scopeStack.Value ??= new Stack<AgentActivityScope>();
            return _scopeStack.Value;
        }
    }

    public IAgentActivityScope StartTrace(
        string sessionId,
        FeatureType feature,
        string? userInput = null,
        UserContext? userContext = null)
    {
        if (!_options.IsEnabled)
        {
            return new NoOpActivityScope();
        }

        var traceId = GenerateTraceId();
        var spanId = GenerateSpanId();

        var context = new TraceContext
        {
            TraceId = traceId,
            SpanId = spanId,
            SessionId = sessionId,
            Feature = feature,
            UserContext = userContext
        };

        _currentContext.Value = context;

        var activity = new AgentActivity
        {
            Id = Guid.NewGuid().ToString(),
            SessionId = sessionId,
            TraceId = traceId,
            SpanId = spanId,
            Feature = feature,
            EventType = ActivityType.AgentProcessStart,
            Name = "Agent Process",
            Status = ActivityStatus.InProgress,
            Level = ActivityLevel.Info,
            StartTime = DateTimeOffset.UtcNow,
            UserContext = userContext,
            Arguments = userInput != null ? new { input = userInput } : null
        };

        // Add global tags
        foreach (var tag in _options.GlobalTags)
        {
            activity.Tags[tag.Key] = tag.Value;
        }

        // Start OpenTelemetry activity
        var otelActivity = AgentActivitySources.Agent.StartActivity(
            "Agent.Process",
            ActivityKind.Server,
            parentContext: default,
            tags: CreateActivityTags(activity));

        var scope = new AgentActivityScope(activity, otelActivity, this, null);
        ScopeStack.Push(scope);

        // Notify sinks
        NotifyActivityStarted(activity);

        _logger.LogDebug(
            "Started trace {TraceId} for session {SessionId} with feature {Feature}",
            traceId, sessionId, feature);

        return scope;
    }

    public IAgentActivityScope StartActivity(
        ActivityType eventType,
        string name,
        ActivityLevel level = ActivityLevel.Info)
    {
        if (!_options.IsEnabled || level < _options.MinimumLevel)
        {
            return new NoOpActivityScope();
        }

        var context = _currentContext.Value;
        if (context == null)
        {
            _logger.LogWarning("StartActivity called without active trace context");
            return new NoOpActivityScope();
        }

        return StartActivityInternal(context, eventType, name, level, context.SpanId);
    }

    public IAgentActivityScope StartChildActivity(
        string parentSpanId,
        ActivityType eventType,
        string name,
        ActivityLevel level = ActivityLevel.Info)
    {
        if (!_options.IsEnabled || level < _options.MinimumLevel)
        {
            return new NoOpActivityScope();
        }

        var context = _currentContext.Value;
        if (context == null)
        {
            _logger.LogWarning("StartChildActivity called without active trace context");
            return new NoOpActivityScope();
        }

        return StartActivityInternal(context, eventType, name, level, parentSpanId);
    }

    private IAgentActivityScope StartActivityInternal(
        TraceContext context,
        ActivityType eventType,
        string name,
        ActivityLevel level,
        string? parentSpanId)
    {
        var spanId = GenerateSpanId();

        // Update context with new span
        var childContext = new TraceContext
        {
            TraceId = context.TraceId,
            SpanId = spanId,
            ParentSpanId = parentSpanId,
            SessionId = context.SessionId,
            Feature = context.Feature,
            UserContext = context.UserContext,
            Baggage = new Dictionary<string, string>(context.Baggage)
        };
        _currentContext.Value = childContext;

        var activity = new AgentActivity
        {
            Id = Guid.NewGuid().ToString(),
            SessionId = context.SessionId,
            TraceId = context.TraceId,
            SpanId = spanId,
            ParentSpanId = parentSpanId,
            Feature = context.Feature,
            EventType = eventType,
            Name = name,
            Status = ActivityStatus.InProgress,
            Level = level,
            StartTime = DateTimeOffset.UtcNow,
            UserContext = context.UserContext
        };

        // Add global tags
        foreach (var tag in _options.GlobalTags)
        {
            activity.Tags[tag.Key] = tag.Value;
        }

        // Get appropriate activity source
        var source = AgentActivitySources.GetSourceForActivityType(eventType);

        // Create parent context for OpenTelemetry
        ActivityContext parentContext = default;
        if (ScopeStack.TryPeek(out var parentScope) && parentScope.OtelActivity != null)
        {
            parentContext = parentScope.OtelActivity.Context;
        }

        var otelActivity = source.StartActivity(
            name,
            ActivityKind.Internal,
            parentContext: parentContext,
            tags: CreateActivityTags(activity));

        var scope = new AgentActivityScope(activity, otelActivity, this, parentSpanId);
        ScopeStack.Push(scope);

        NotifyActivityStarted(activity);

        return scope;
    }

    public void RecordActivity(AgentActivity activity)
    {
        if (!_options.IsEnabled) return;

        NotifyActivityCompleted(activity);
    }

    public IAgentActivityScope RecordMemoryOperation(MemoryOperationInfo info)
    {
        var scope = StartActivity(
            info.OperationType switch
            {
                MemoryOperationType.Retrieve => ActivityType.MemoryRetrieve,
                MemoryOperationType.Store => ActivityType.MemoryStore,
                MemoryOperationType.Update => ActivityType.MemoryUpdate,
                MemoryOperationType.Delete => ActivityType.MemoryDelete,
                _ => ActivityType.MemoryRetrieve
            },
            $"Memory.{info.OperationType}");

        scope.Activity.Metadata["MemoryOperationInfo"] = info;
        
        scope.AddTag(AgentSemanticConventions.MemoryOperationType, info.OperationType.ToString());
        scope.AddTag(AgentSemanticConventions.MemoryStoreType, info.MemoryStoreType);
        
        if (info.MessagesRetrieved.HasValue)
            scope.AddMetric(AgentSemanticConventions.MemoryMessagesRetrieved, info.MessagesRetrieved.Value);
        if (info.MessagesStored.HasValue)
            scope.AddMetric(AgentSemanticConventions.MemoryMessagesStored, info.MessagesStored.Value);
        if (info.ContextTokens.HasValue)
            scope.AddMetric(AgentSemanticConventions.MemoryContextTokens, info.ContextTokens.Value);
        
        scope.AddTag(AgentSemanticConventions.MemoryUsedCache, info.UsedCache.ToString());

        return scope;
    }

    public IAgentActivityScope RecordLLMOperation(LLMOperationInfo info)
    {
        var scope = StartActivity(ActivityType.LLMGeneration, $"LLM.Generate.{info.ModelName}");

        scope.Activity.Metadata["LLMOperationInfo"] = info;

        scope.AddTag(AgentSemanticConventions.LlmModel, info.ModelName);
        scope.AddTag(AgentSemanticConventions.LlmProvider, info.Provider ?? "unknown");
        scope.AddTag(AgentSemanticConventions.LlmStreaming, info.IsStreaming.ToString());
        
        if (info.InputTokens.HasValue)
            scope.AddMetric(AgentSemanticConventions.LlmInputTokens, info.InputTokens.Value);
        if (info.OutputTokens.HasValue)
            scope.AddMetric(AgentSemanticConventions.LlmOutputTokens, info.OutputTokens.Value);
        if (info.TotalTokens.HasValue)
            scope.AddMetric(AgentSemanticConventions.LlmTotalTokens, info.TotalTokens.Value);
        if (info.Temperature.HasValue)
            scope.AddMetric(AgentSemanticConventions.LlmTemperature, info.Temperature.Value);
        if (info.EstimatedCostUsd.HasValue)
            scope.AddMetric(AgentSemanticConventions.LlmEstimatedCost, (double)info.EstimatedCostUsd.Value);

        return scope;
    }

    public IAgentActivityScope RecordEmbeddingOperation(EmbeddingOperationInfo info)
    {
        var scope = StartActivity(ActivityType.EmbeddingGeneration, $"Embedding.Generate.{info.ModelName}");

        scope.Activity.Metadata["EmbeddingOperationInfo"] = info;

        scope.AddTag(AgentSemanticConventions.EmbeddingModel, info.ModelName);
        scope.AddTag(AgentSemanticConventions.EmbeddingProvider, info.Provider ?? "unknown");
        scope.AddMetric(AgentSemanticConventions.EmbeddingDimensions, info.Dimensions);
        scope.AddMetric(AgentSemanticConventions.EmbeddingTextCount, info.TextCount);
        
        if (info.TokensUsed.HasValue)
            scope.AddMetric(AgentSemanticConventions.EmbeddingTokensUsed, info.TokensUsed.Value);

        return scope;
    }

    public IAgentActivityScope RecordKnowledgeBaseOperation(KnowledgeBaseOperationInfo info)
    {
        var scope = StartActivity(
            info.OperationType == KnowledgeBaseOperationType.Query 
                ? ActivityType.KnowledgeBaseQuery 
                : ActivityType.DocumentRetrieval,
            $"KnowledgeBase.{info.OperationType}");

        scope.Activity.Metadata["KnowledgeBaseOperationInfo"] = info;

        scope.AddTag(AgentSemanticConventions.KbName, info.KnowledgeBaseName);
        scope.AddTag(AgentSemanticConventions.KbVectorStoreType, info.VectorStoreType);
        scope.AddTag(AgentSemanticConventions.KbOperationType, info.OperationType.ToString());
        
        if (info.TopK.HasValue)
            scope.AddMetric(AgentSemanticConventions.KbTopK, info.TopK.Value);
        scope.AddMetric(AgentSemanticConventions.KbResultCount, info.ResultCount);
        
        if (info.MaxRelevanceScore.HasValue)
            scope.AddMetric(AgentSemanticConventions.KbMaxRelevanceScore, info.MaxRelevanceScore.Value);
        if (info.AverageRelevanceScore.HasValue)
            scope.AddMetric(AgentSemanticConventions.KbAvgRelevanceScore, info.AverageRelevanceScore.Value);

        return scope;
    }

    public IAgentActivityScope RecordToolExecution(ToolExecutionInfo info)
    {
        var scope = StartActivity(ActivityType.ToolCalling, $"Tool.Execute.{info.ToolName}");

        scope.Activity.Metadata["ToolExecutionInfo"] = info;

        scope.AddTag(AgentSemanticConventions.ToolName, info.ToolName);
        scope.AddTag(AgentSemanticConventions.ToolType, info.ToolType.ToString());
        scope.AddMetric(AgentSemanticConventions.ToolIteration, info.IterationNumber);
        scope.AddMetric(AgentSemanticConventions.ToolMaxIterations, info.MaxIterations);

        return scope;
    }

    public IAgentActivityScope RecordQueryOperation(QueryOperationInfo info)
    {
        var scope = StartActivity(
            info.OperationType switch
            {
                QueryOperationType.Preparation => ActivityType.QueryPreparation,
                QueryOperationType.Transformation => ActivityType.QueryTransformation,
                _ => ActivityType.QueryExecution
            },
            $"Query.{info.OperationType}");

        scope.Activity.Metadata["QueryOperationInfo"] = info;

        scope.AddTag(AgentSemanticConventions.QueryOperationType, info.OperationType.ToString());
        scope.AddTag(AgentSemanticConventions.QueryWasTransformed, info.WasTransformed.ToString());
        
        if (info.DetectedIntent != null)
            scope.AddTag(AgentSemanticConventions.QueryDetectedIntent, info.DetectedIntent);
        if (info.IntentConfidence.HasValue)
            scope.AddMetric(AgentSemanticConventions.QueryIntentConfidence, info.IntentConfidence.Value);

        return scope;
    }

    public void AddTag(string key, string value)
    {
        if (ScopeStack.TryPeek(out var scope))
        {
            scope.AddTag(key, value);
        }
    }

    public void AddMetric(string key, double value)
    {
        if (ScopeStack.TryPeek(out var scope))
        {
            scope.AddMetric(key, value);
        }
    }

    public void AddMetadata(string key, object value)
    {
        if (ScopeStack.TryPeek(out var scope))
        {
            scope.AddMetadata(key, value);
        }
    }

    public void RecordError(Exception exception)
    {
        if (ScopeStack.TryPeek(out var scope))
        {
            scope.Fail(exception);
        }
    }

    public void RecordError(string errorMessage, string? errorCode = null)
    {
        if (ScopeStack.TryPeek(out var scope))
        {
            scope.Fail(errorMessage, errorCode);
        }
    }

    internal void OnScopeDisposed(AgentActivityScope scope, string? parentSpanId)
    {
        // Pop from stack
        if (ScopeStack.TryPeek(out var topScope) && topScope == scope)
        {
            ScopeStack.Pop();
        }

        // Restore parent context
        if (parentSpanId != null && _currentContext.Value != null)
        {
            _currentContext.Value = new TraceContext
            {
                TraceId = _currentContext.Value.TraceId,
                SpanId = parentSpanId,
                SessionId = _currentContext.Value.SessionId,
                Feature = _currentContext.Value.Feature,
                UserContext = _currentContext.Value.UserContext,
                Baggage = _currentContext.Value.Baggage
            };
        }

        NotifyActivityCompleted(scope.Activity);
    }

    private void NotifyActivityStarted(AgentActivity activity)
    {
        foreach (var sink in _sinks)
        {
            try
            {
                _ = sink.OnActivityStarted(activity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error notifying sink of activity start");
            }
        }
    }

    private void NotifyActivityCompleted(AgentActivity activity)
    {
        foreach (var sink in _sinks)
        {
            try
            {
                _ = sink.OnActivityCompleted(activity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error notifying sink of activity completion");
            }
        }
    }

    private static IEnumerable<KeyValuePair<string, object?>> CreateActivityTags(AgentActivity activity)
    {
        yield return new(AgentSemanticConventions.SessionId, activity.SessionId);
        yield return new(AgentSemanticConventions.FeatureType, activity.Feature.ToString());
        yield return new(AgentSemanticConventions.EventType, activity.EventType.ToString());

        if (activity.UserContext != null)
        {
            yield return new(AgentSemanticConventions.UserId, activity.UserContext.UserId);
            if (activity.UserContext.TenantId != null)
                yield return new(AgentSemanticConventions.UserTenantId, activity.UserContext.TenantId);
        }

        foreach (var tag in activity.Tags)
        {
            yield return new(tag.Key, tag.Value);
        }
    }

    private static string GenerateTraceId() => Guid.NewGuid().ToString("N");
    private static string GenerateSpanId() => Guid.NewGuid().ToString("N")[..16];
}

/// <summary>
/// Activity scope implementation that wraps OpenTelemetry Activity
/// </summary>
public class AgentActivityScope : IAgentActivityScope
{
    private readonly AgentTracer _tracer;
    private readonly string? _parentSpanId;
    private bool _disposed;

    internal Activity? OtelActivity { get; }

    public AgentActivity Activity { get; }
    public string SpanId => Activity.SpanId;
    public string TraceId => Activity.TraceId;

    public AgentActivityScope(
        AgentActivity activity,
        Activity? otelActivity,
        AgentTracer tracer,
        string? parentSpanId)
    {
        Activity = activity;
        OtelActivity = otelActivity;
        _tracer = tracer;
        _parentSpanId = parentSpanId;
    }

    public IAgentActivityScope SetResponse(object response)
    {
        Activity.Response = response;
        return this;
    }

    public IAgentActivityScope SetArguments(object arguments)
    {
        Activity.Arguments = arguments;
        return this;
    }

    public IAgentActivityScope AddTag(string key, string value)
    {
        Activity.Tags[key] = value;
        OtelActivity?.SetTag(key, value);
        return this;
    }

    public IAgentActivityScope AddMetric(string key, double value)
    {
        Activity.Metrics[key] = value;
        OtelActivity?.SetTag(key, value);
        return this;
    }

    public IAgentActivityScope AddMetadata(string key, object value)
    {
        Activity.Metadata[key] = value;
        return this;
    }

    public void Complete(object? response = null)
    {
        Activity.Complete(response);
        OtelActivity?.SetStatus(ActivityStatusCode.Ok);
    }

    public void Fail(Exception exception)
    {
        Activity.Fail(exception);
        OtelActivity?.SetStatus(ActivityStatusCode.Error, exception.Message);
        OtelActivity?.SetError(exception);
    }

    public void Fail(string errorMessage, string? errorCode = null)
    {
        Activity.Fail(errorMessage, errorCode);
        OtelActivity?.SetStatus(ActivityStatusCode.Error, errorMessage);
        OtelActivity?.SetTag(AgentSemanticConventions.ErrorMessage, errorMessage);
        if (errorCode != null)
            OtelActivity?.SetTag(AgentSemanticConventions.ErrorCode, errorCode);
    }

    public IAgentActivityScope StartChild(
        ActivityType eventType,
        string name,
        ActivityLevel level = ActivityLevel.Info)
    {
        return _tracer.StartChildActivity(SpanId, eventType, name, level);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (Activity.Status == ActivityStatus.InProgress)
        {
            Activity.Complete();
        }

        OtelActivity?.Dispose();
        _tracer.OnScopeDisposed(this, _parentSpanId);
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// No-op activity scope for when tracing is disabled
/// </summary>
public class NoOpActivityScope : IAgentActivityScope
{
    public AgentActivity Activity { get; } = new();
    public string SpanId => string.Empty;
    public string TraceId => string.Empty;

    public IAgentActivityScope SetResponse(object response) => this;
    public IAgentActivityScope SetArguments(object arguments) => this;
    public IAgentActivityScope AddTag(string key, string value) => this;
    public IAgentActivityScope AddMetric(string key, double value) => this;
    public IAgentActivityScope AddMetadata(string key, object value) => this;
    public void Complete(object? response = null) { }
    public void Fail(Exception exception) { }
    public void Fail(string errorMessage, string? errorCode = null) { }
    public IAgentActivityScope StartChild(ActivityType eventType, string name, ActivityLevel level = ActivityLevel.Info) => this;
    public void Dispose() { }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
