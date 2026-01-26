using System.Collections.Concurrent;

namespace Chat.Api.Realtime;

public sealed class RoomPresenceTracker
{
    // roomId -> set(connectionId)
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, byte>> _roomConnections = new();

    public int GetConnectedUsers(Guid roomId)
        => _roomConnections.TryGetValue(roomId, out var connections) ? connections.Count : 0;

    public IReadOnlyDictionary<Guid, int> SnapshotCounts()
        => _roomConnections.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Count);

    public void Add(Guid roomId, string connectionId)
    {
        var set = _roomConnections.GetOrAdd(roomId, static _ => new ConcurrentDictionary<string, byte>());
        set.TryAdd(connectionId, 0);
    }

    public void Remove(Guid roomId, string connectionId)
    {
        if (!_roomConnections.TryGetValue(roomId, out var set))
        {
            return;
        }

        set.TryRemove(connectionId, out _);

        // Avoid unbounded growth: remove empty rooms.
        if (set.IsEmpty)
        {
            _roomConnections.TryRemove(roomId, out _);
        }
    }
}


