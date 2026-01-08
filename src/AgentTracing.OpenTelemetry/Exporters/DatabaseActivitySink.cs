using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Threading.Channels;

namespace AgentTracing.OpenTelemetry.Exporters;

/// <summary>
/// Activity sink that exports to a database
/// Uses buffering and batching for performance
/// </summary>
public class DatabaseActivitySink : ActivitySinkBase, IDisposable
{
    private readonly ILogger<DatabaseActivitySink> _logger;
    private readonly ITraceRepository _repository;
    private readonly AgentTracingOptions _options;
    private readonly Channel<AgentActivity> _activityChannel;
    private readonly ConcurrentDictionary<string, AgentTrace> _activeTraces = new();
    private readonly Task _processingTask;
    private readonly CancellationTokenSource _cts = new();
    private readonly Timer _flushTimer;
    private bool _disposed;

    public DatabaseActivitySink(
        ILogger<DatabaseActivitySink> logger,
        ITraceRepository repository,
        IOptions<AgentTracingOptions> options)
    {
        _logger = logger;
        _repository = repository;
        _options = options.Value;

        // Create bounded channel for backpressure
        _activityChannel = Channel.CreateBounded<AgentActivity>(
            new BoundedChannelOptions(_options.Performance.BufferSize)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false
            });

        // Start background processing task
        _processingTask = ProcessActivitiesAsync(_cts.Token);

        // Setup periodic flush timer
        _flushTimer = new Timer(
            _ => _ = FlushAsync(),
            null,
            TimeSpan.FromMilliseconds(_options.Performance.FlushIntervalMs),
            TimeSpan.FromMilliseconds(_options.Performance.FlushIntervalMs));
    }

    protected override async Task ProcessActivityStarted(AgentActivity activity, CancellationToken cancellationToken)
    {
        // Track trace starts
        if (activity.EventType == ActivityType.AgentProcessStart)
        {
            var trace = new AgentTrace
            {
                TraceId = activity.TraceId,
                SessionId = activity.SessionId,
                UserContext = activity.UserContext,
                Feature = activity.Feature,
                UserInput = activity.Arguments?.ToString(),
                StartTime = activity.StartTime,
                Status = ActivityStatus.InProgress,
                RootSpanId = activity.SpanId
            };
            _activeTraces.TryAdd(activity.TraceId, trace);
        }

        // Queue for processing
        await _activityChannel.Writer.WriteAsync(activity, cancellationToken);
    }

    protected override async Task ProcessActivityCompleted(AgentActivity activity, CancellationToken cancellationToken)
    {
        // Update trace if this is the root span completing
        if (activity.EventType == ActivityType.AgentProcessEnd || 
            (activity.EventType == ActivityType.AgentProcessStart && activity.Status != ActivityStatus.InProgress))
        {
            if (_activeTraces.TryRemove(activity.TraceId, out var trace))
            {
                trace.EndTime = activity.EndTime ?? DateTimeOffset.UtcNow;
                trace.Status = activity.Status;
                trace.FinalResponse = activity.Response?.ToString();
                trace.Error = activity.Error;

                // Queue trace completion
                await SaveTraceAsync(trace, cancellationToken);
            }
        }

        // Queue activity completion
        await _activityChannel.Writer.WriteAsync(activity, cancellationToken);
    }

    protected override async Task ProcessTraceCompleted(AgentTrace trace, CancellationToken cancellationToken)
    {
        await SaveTraceAsync(trace, cancellationToken);
    }

    private async Task SaveTraceAsync(AgentTrace trace, CancellationToken cancellationToken)
    {
        try
        {
            trace.CalculateSummary();
            await _repository.SaveTraceAsync(trace, cancellationToken);
            _logger.LogDebug("Saved trace {TraceId} with {ActivityCount} activities",
                trace.TraceId, trace.Activities.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save trace {TraceId}", trace.TraceId);
        }
    }

    private async Task ProcessActivitiesAsync(CancellationToken cancellationToken)
    {
        var batch = new List<AgentActivity>();
        var batchTimeout = TimeSpan.FromMilliseconds(_options.Performance.FlushIntervalMs / 2);

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                batch.Clear();

                // Collect batch
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(batchTimeout);

                try
                {
                    while (batch.Count < _options.Performance.MaxBatchSize)
                    {
                        if (_activityChannel.Reader.TryRead(out var activity))
                        {
                            batch.Add(activity);
                        }
                        else if (batch.Count > 0)
                        {
                            break;
                        }
                        else
                        {
                            // Wait for at least one item
                            activity = await _activityChannel.Reader.ReadAsync(cts.Token);
                            batch.Add(activity);
                        }
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // Batch timeout - process what we have
                }

                if (batch.Count > 0)
                {
                    await ProcessBatchAsync(batch, cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing activity batch");
                await Task.Delay(1000, cancellationToken);
            }
        }

        // Process remaining items
        while (_activityChannel.Reader.TryRead(out var remaining))
        {
            batch.Add(remaining);
        }

        if (batch.Count > 0)
        {
            await ProcessBatchAsync(batch, CancellationToken.None);
        }
    }

    private async Task ProcessBatchAsync(List<AgentActivity> batch, CancellationToken cancellationToken)
    {
        try
        {
            await _repository.SaveActivitiesBatchAsync(batch, cancellationToken);
            _logger.LogDebug("Saved batch of {Count} activities", batch.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save activity batch of {Count} items", batch.Count);
        }
    }

    public override async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        // Wait for channel to drain (with timeout)
        var timeout = TimeSpan.FromMilliseconds(_options.Performance.ExportTimeoutMs);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);

        try
        {
            while (_activityChannel.Reader.Count > 0 && !cts.Token.IsCancellationRequested)
            {
                await Task.Delay(100, cts.Token);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Flush timed out with {Count} items remaining", 
                _activityChannel.Reader.Count);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _flushTimer.Dispose();
        _activityChannel.Writer.Complete();
        _cts.Cancel();

        try
        {
            _processingTask.Wait(TimeSpan.FromSeconds(5));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during DatabaseActivitySink disposal");
        }

        _cts.Dispose();
    }
}
