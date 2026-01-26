using Chat.Api.Realtime;
using FluentAssertions;

namespace Chat.Tests.Realtime;

public sealed class RoomPresenceTrackerTests
{
    [Fact]
    public void Add_and_Remove_tracks_room_connections_and_removes_empty_rooms()
    {
        var tracker = new RoomPresenceTracker();
        var roomId = Guid.NewGuid();

        tracker.GetConnectedUsers(roomId).Should().Be(0);

        tracker.Add(roomId, "c1");
        tracker.Add(roomId, "c2");
        tracker.GetConnectedUsers(roomId).Should().Be(2);

        tracker.Remove(roomId, "c1");
        tracker.GetConnectedUsers(roomId).Should().Be(1);

        tracker.Remove(roomId, "c2");
        tracker.GetConnectedUsers(roomId).Should().Be(0);

        tracker.SnapshotCounts().Should().NotContainKey(roomId);
    }
}


