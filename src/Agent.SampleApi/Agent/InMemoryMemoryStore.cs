using System.Collections.Concurrent;

namespace Agent.SampleApi.Agent;

public sealed class InMemoryMemoryStore : IMemoryStore
{
    private readonly ConcurrentDictionary<string, List<ChatMessage>> _bySession = new();

    public Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(string sessionId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _bySession.TryGetValue(sessionId, out var list);
        return Task.FromResult<IReadOnlyList<ChatMessage>>(list?.ToList() ?? []);
    }

    public Task AppendAsync(string sessionId, ChatMessage message, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var list = _bySession.GetOrAdd(sessionId, _ => new List<ChatMessage>());
        lock (list)
        {
            list.Add(message);
        }
        return Task.CompletedTask;
    }
}

