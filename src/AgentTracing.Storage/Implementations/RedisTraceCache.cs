using AgentTracing.Core.Models;
using AgentTracing.Storage.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System.Text.Json;

namespace AgentTracing.Storage.Implementations;

/// <summary>
/// Redis implementation of trace caching
/// </summary>
public class RedisTraceCache : ITraceCache, IDisposable
{
    private readonly ILogger<RedisTraceCache> _logger;
    private readonly ConnectionMultiplexer _redis;
    private readonly IDatabase _db;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly TimeSpan _defaultExpiry;
    private readonly string _keyPrefix;

    public RedisTraceCache(
        ILogger<RedisTraceCache> logger,
        IOptions<Core.Abstractions.AgentTracingOptions> options)
    {
        _logger = logger;
        _defaultExpiry = TimeSpan.FromMinutes(options.Value.Storage.CacheTtlMinutes);
        _keyPrefix = "agent_trace:";

        var connectionString = options.Value.Storage.RedisConnectionString
            ?? throw new InvalidOperationException("Redis connection string not configured");

        _redis = ConnectionMultiplexer.Connect(connectionString);
        _db = _redis.GetDatabase();

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    public async Task<AgentTrace?> GetTraceAsync(string traceId, CancellationToken cancellationToken = default)
    {
        try
        {
            var key = GetTraceKey(traceId);
            var value = await _db.StringGetAsync(key);

            if (value.IsNullOrEmpty)
                return null;

            return JsonSerializer.Deserialize<AgentTrace>(value!, _jsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get trace {TraceId} from cache", traceId);
            return null;
        }
    }

    public async Task SetTraceAsync(AgentTrace trace, TimeSpan? expiry = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var key = GetTraceKey(trace.TraceId);
            var value = JsonSerializer.Serialize(trace, _jsonOptions);

            await _db.StringSetAsync(key, value, expiry ?? _defaultExpiry);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to set trace {TraceId} in cache", trace.TraceId);
        }
    }

    public async Task RemoveTraceAsync(string traceId, CancellationToken cancellationToken = default)
    {
        try
        {
            var key = GetTraceKey(traceId);
            await _db.KeyDeleteAsync(key);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to remove trace {TraceId} from cache", traceId);
        }
    }

    public async Task<IReadOnlyList<AgentActivity>> GetRecentActivitiesAsync(
        string sessionId,
        int count = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var key = GetSessionActivitiesKey(sessionId);
            var values = await _db.ListRangeAsync(key, 0, count - 1);

            return values
                .Where(v => !v.IsNullOrEmpty)
                .Select(v => JsonSerializer.Deserialize<AgentActivity>(v!, _jsonOptions)!)
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get recent activities for session {SessionId}", sessionId);
            return Array.Empty<AgentActivity>();
        }
    }

    public async Task AddActivityToSessionAsync(
        string sessionId,
        AgentActivity activity,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var key = GetSessionActivitiesKey(sessionId);
            var value = JsonSerializer.Serialize(activity, _jsonOptions);

            // Add to the beginning of the list (most recent first)
            await _db.ListLeftPushAsync(key, value);

            // Trim to keep only recent activities
            await _db.ListTrimAsync(key, 0, 999);

            // Set expiry on the list
            await _db.KeyExpireAsync(key, _defaultExpiry);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to add activity to session {SessionId} cache", sessionId);
        }
    }

    /// <summary>
    /// Gets real-time activity count for a session
    /// </summary>
    public async Task<long> GetSessionActivityCountAsync(string sessionId)
    {
        try
        {
            var key = GetSessionActivitiesKey(sessionId);
            return await _db.ListLengthAsync(key);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get activity count for session {SessionId}", sessionId);
            return 0;
        }
    }

    /// <summary>
    /// Stores active trace information for real-time monitoring
    /// </summary>
    public async Task SetActiveTraceAsync(string traceId, string sessionId, FeatureType feature)
    {
        try
        {
            var key = $"{_keyPrefix}active:{traceId}";
            var value = JsonSerializer.Serialize(new
            {
                TraceId = traceId,
                SessionId = sessionId,
                Feature = feature,
                StartTime = DateTimeOffset.UtcNow
            }, _jsonOptions);

            await _db.StringSetAsync(key, value, TimeSpan.FromMinutes(30));

            // Add to active traces set
            await _db.SetAddAsync($"{_keyPrefix}active_traces", traceId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to set active trace {TraceId}", traceId);
        }
    }

    /// <summary>
    /// Removes trace from active set
    /// </summary>
    public async Task RemoveActiveTraceAsync(string traceId)
    {
        try
        {
            await _db.KeyDeleteAsync($"{_keyPrefix}active:{traceId}");
            await _db.SetRemoveAsync($"{_keyPrefix}active_traces", traceId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to remove active trace {TraceId}", traceId);
        }
    }

    /// <summary>
    /// Gets all currently active traces
    /// </summary>
    public async Task<IReadOnlyList<string>> GetActiveTracesAsync()
    {
        try
        {
            var members = await _db.SetMembersAsync($"{_keyPrefix}active_traces");
            return members.Select(m => m.ToString()).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get active traces");
            return Array.Empty<string>();
        }
    }

    /// <summary>
    /// Publishes activity update for real-time subscribers
    /// </summary>
    public async Task PublishActivityUpdateAsync(string sessionId, AgentActivity activity)
    {
        try
        {
            var channel = $"{_keyPrefix}updates:{sessionId}";
            var message = JsonSerializer.Serialize(activity, _jsonOptions);
            await _redis.GetSubscriber().PublishAsync(RedisChannel.Literal(channel), message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish activity update for session {SessionId}", sessionId);
        }
    }

    /// <summary>
    /// Subscribes to activity updates for a session
    /// </summary>
    public async Task SubscribeToActivityUpdatesAsync(
        string sessionId,
        Action<AgentActivity> handler)
    {
        var channel = $"{_keyPrefix}updates:{sessionId}";
        await _redis.GetSubscriber().SubscribeAsync(RedisChannel.Literal(channel), (_, message) =>
        {
            try
            {
                var activity = JsonSerializer.Deserialize<AgentActivity>(message!, _jsonOptions);
                if (activity != null)
                {
                    handler(activity);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to deserialize activity update");
            }
        });
    }

    private string GetTraceKey(string traceId) => $"{_keyPrefix}trace:{traceId}";
    private string GetSessionActivitiesKey(string sessionId) => $"{_keyPrefix}session:{sessionId}:activities";

    public void Dispose()
    {
        _redis.Dispose();
    }
}
