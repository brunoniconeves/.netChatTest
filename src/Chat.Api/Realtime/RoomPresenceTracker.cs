using System.Collections.Concurrent;

namespace Chat.Api.Realtime;

public sealed class RoomPresenceTracker
{
    private sealed record PresenceEntry(Guid UserId, string UserName);

    // roomId -> connectionId -> presence
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, PresenceEntry>> _roomConnections = new();

    public int GetConnectedUsers(Guid roomId)
    {
        if (!_roomConnections.TryGetValue(roomId, out var connections))
        {
            return 0;
        }

        // Count unique users (not connections).
        var unique = new HashSet<Guid>();
        foreach (var entry in connections.Values)
        {
            unique.Add(entry.UserId);
        }

        return unique.Count;
    }

    public IReadOnlyList<string> GetOnlineUsers(Guid roomId)
    {
        if (!_roomConnections.TryGetValue(roomId, out var connections))
        {
            return Array.Empty<string>();
        }

        // Prefer unique by UserId.
        var seen = new HashSet<Guid>();
        var list = new List<string>();
        foreach (var entry in connections.Values)
        {
            if (seen.Add(entry.UserId))
            {
                list.Add(entry.UserName);
            }
        }

        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    public IReadOnlyDictionary<Guid, int> SnapshotCounts()
    {
        var dict = new Dictionary<Guid, int>();
        foreach (var kvp in _roomConnections)
        {
            dict[kvp.Key] = GetConnectedUsers(kvp.Key);
        }
        return dict;
    }

    public void Add(Guid roomId, string connectionId, Guid userId, string userName)
    {
        var set = _roomConnections.GetOrAdd(roomId, static _ => new ConcurrentDictionary<string, PresenceEntry>());
        set[connectionId] = new PresenceEntry(userId, userName);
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


