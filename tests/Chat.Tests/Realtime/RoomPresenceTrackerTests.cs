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
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();

        tracker.GetConnectedUsers(roomId).Should().Be(0);

        tracker.Add(roomId, "c1", user1, "u1");
        tracker.Add(roomId, "c2", user2, "u2");
        tracker.GetConnectedUsers(roomId).Should().Be(2);

        tracker.Remove(roomId, "c1");
        tracker.GetConnectedUsers(roomId).Should().Be(1);

        tracker.Remove(roomId, "c2");
        tracker.GetConnectedUsers(roomId).Should().Be(0);

        tracker.SnapshotCounts().Should().NotContainKey(roomId);
    }

    [Fact]
    public void Multiple_connections_for_same_user_counts_once_and_list_is_deduped()
    {
        var tracker = new RoomPresenceTracker();
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        tracker.Add(roomId, "c1", userId, "Bruno");
        tracker.Add(roomId, "c2", userId, "Bruno");

        tracker.GetConnectedUsers(roomId).Should().Be(1);
        tracker.GetOnlineUsers(roomId).Should().BeEquivalentTo(new[] { "Bruno" });
    }
}


