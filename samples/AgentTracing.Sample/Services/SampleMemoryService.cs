using AgentTracing.Core.Models;

namespace AgentTracing.Sample.Services;

/// <summary>
/// Sample memory service for managing conversation history
/// </summary>
public class SampleMemoryService
{
    private readonly Dictionary<string, List<ConversationMessage>> _sessionMessages = new();
    private readonly object _lock = new();
    private readonly ILogger<SampleMemoryService> _logger;

    public SampleMemoryService(ILogger<SampleMemoryService> logger)
    {
        _logger = logger;
    }

    public Task<IReadOnlyList<ConversationMessage>> GetMessagesAsync(
        string sessionId,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Retrieving messages for session {SessionId}", sessionId);

        lock (_lock)
        {
            if (!_sessionMessages.TryGetValue(sessionId, out var messages))
            {
                return Task.FromResult<IReadOnlyList<ConversationMessage>>(Array.Empty<ConversationMessage>());
            }

            var result = limit.HasValue
                ? messages.TakeLast(limit.Value).ToList()
                : messages.ToList();

            return Task.FromResult<IReadOnlyList<ConversationMessage>>(result);
        }
    }

    public Task AddMessageAsync(
        string sessionId,
        ConversationMessage message,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Adding message to session {SessionId}", sessionId);

        lock (_lock)
        {
            if (!_sessionMessages.TryGetValue(sessionId, out var messages))
            {
                messages = new List<ConversationMessage>();
                _sessionMessages[sessionId] = messages;
            }

            messages.Add(message);
        }

        return Task.CompletedTask;
    }

    public Task ClearSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Clearing session {SessionId}", sessionId);

        lock (_lock)
        {
            _sessionMessages.Remove(sessionId);
        }

        return Task.CompletedTask;
    }

    public Task<int> GetMessageCountAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            return Task.FromResult(
                _sessionMessages.TryGetValue(sessionId, out var messages) 
                    ? messages.Count 
                    : 0);
        }
    }
}
