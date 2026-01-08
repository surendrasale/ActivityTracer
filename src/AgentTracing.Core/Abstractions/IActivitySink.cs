using AgentTracing.Core.Models;

namespace AgentTracing.Core.Abstractions;

/// <summary>
/// Interface for activity sinks that receive and process activities
/// Multiple sinks can be registered to handle activities differently
/// </summary>
public interface IActivitySink
{
    /// <summary>
    /// Called when an activity starts
    /// </summary>
    Task OnActivityStarted(AgentActivity activity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Called when an activity completes (success or failure)
    /// </summary>
    Task OnActivityCompleted(AgentActivity activity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Called when a trace is completed
    /// </summary>
    Task OnTraceCompleted(AgentTrace trace, CancellationToken cancellationToken = default);

    /// <summary>
    /// Flushes any buffered activities
    /// </summary>
    Task FlushAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Base class for activity sinks with common functionality
/// </summary>
public abstract class ActivitySinkBase : IActivitySink
{
    /// <summary>
    /// Whether the sink is enabled
    /// </summary>
    public virtual bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Minimum activity level to process
    /// </summary>
    public virtual ActivityLevel MinimumLevel { get; set; } = ActivityLevel.Info;

    public virtual async Task OnActivityStarted(AgentActivity activity, CancellationToken cancellationToken = default)
    {
        if (!ShouldProcess(activity)) return;
        await ProcessActivityStarted(activity, cancellationToken);
    }

    public virtual async Task OnActivityCompleted(AgentActivity activity, CancellationToken cancellationToken = default)
    {
        if (!ShouldProcess(activity)) return;
        await ProcessActivityCompleted(activity, cancellationToken);
    }

    public virtual async Task OnTraceCompleted(AgentTrace trace, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled) return;
        await ProcessTraceCompleted(trace, cancellationToken);
    }

    public virtual Task FlushAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// Determines if an activity should be processed
    /// </summary>
    protected virtual bool ShouldProcess(AgentActivity activity)
    {
        return IsEnabled && activity.Level >= MinimumLevel;
    }

    /// <summary>
    /// Processes an activity start event
    /// </summary>
    protected abstract Task ProcessActivityStarted(AgentActivity activity, CancellationToken cancellationToken);

    /// <summary>
    /// Processes an activity completion event
    /// </summary>
    protected abstract Task ProcessActivityCompleted(AgentActivity activity, CancellationToken cancellationToken);

    /// <summary>
    /// Processes a trace completion event
    /// </summary>
    protected abstract Task ProcessTraceCompleted(AgentTrace trace, CancellationToken cancellationToken);
}

/// <summary>
/// Composite sink that forwards to multiple sinks
/// </summary>
public class CompositeActivitySink : IActivitySink
{
    private readonly List<IActivitySink> _sinks;

    public CompositeActivitySink(IEnumerable<IActivitySink> sinks)
    {
        _sinks = sinks.ToList();
    }

    public async Task OnActivityStarted(AgentActivity activity, CancellationToken cancellationToken = default)
    {
        var tasks = _sinks.Select(s => s.OnActivityStarted(activity, cancellationToken));
        await Task.WhenAll(tasks);
    }

    public async Task OnActivityCompleted(AgentActivity activity, CancellationToken cancellationToken = default)
    {
        var tasks = _sinks.Select(s => s.OnActivityCompleted(activity, cancellationToken));
        await Task.WhenAll(tasks);
    }

    public async Task OnTraceCompleted(AgentTrace trace, CancellationToken cancellationToken = default)
    {
        var tasks = _sinks.Select(s => s.OnTraceCompleted(trace, cancellationToken));
        await Task.WhenAll(tasks);
    }

    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        var tasks = _sinks.Select(s => s.FlushAsync(cancellationToken));
        await Task.WhenAll(tasks);
    }
}
