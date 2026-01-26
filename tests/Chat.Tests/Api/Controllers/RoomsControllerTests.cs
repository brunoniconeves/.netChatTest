using Chat.Api.Api.Rooms;
using Chat.Api.Domain.Entities;
using Chat.Api.Infrastructure.Persistence;
using Chat.Api.Realtime;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chat.Tests.Api.Controllers;

public sealed class RoomsControllerTests
{
    [Fact]
    public async Task List_returns_rooms_with_presence_and_persisted_message_counts()
    {
        await using var db = CreateDb();

        var room1 = new ChatRoom { Id = Guid.NewGuid(), Slug = "general", Name = "General" };
        var room2 = new ChatRoom { Id = Guid.NewGuid(), Slug = "random", Name = "Random" };
        db.ChatRooms.AddRange(room1, room2);

        db.ChatMessages.AddRange(
            new ChatMessage { Id = Guid.NewGuid(), RoomId = room1.Id, UserId = Guid.NewGuid(), UserName = "u", Text = "m1", CreatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new ChatMessage { Id = Guid.NewGuid(), RoomId = room1.Id, UserId = Guid.NewGuid(), UserName = "u", Text = "m2", CreatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc) },
            new ChatMessage { Id = Guid.NewGuid(), RoomId = room2.Id, UserId = Guid.NewGuid(), UserName = "u", Text = "m3", CreatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 2, DateTimeKind.Utc) }
        );
        await db.SaveChangesAsync();

        var presence = new RoomPresenceTracker();
        presence.Add(room1.Id, "c1");
        presence.Add(room1.Id, "c2");

        var controller = new RoomsController(db, presence);

        var result = await controller.List(CancellationToken.None);
        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var payload = ok.Value.Should().BeAssignableTo<List<RoomListItemDto>>().Subject;

        payload.Should().HaveCount(2);
        payload.Single(x => x.Id == room1.Id).ConnectedUsers.Should().Be(2);
        payload.Single(x => x.Id == room1.Id).PersistedMessageCount.Should().Be(2);
        payload.Single(x => x.Id == room2.Id).ConnectedUsers.Should().Be(0);
        payload.Single(x => x.Id == room2.Id).PersistedMessageCount.Should().Be(1);
    }

    [Fact]
    public async Task GetMessages_returns_NotFound_when_room_does_not_exist()
    {
        await using var db = CreateDb();
        var controller = new RoomsController(db, new RoomPresenceTracker());

        var result = await controller.GetMessages(Guid.NewGuid(), take: 50, CancellationToken.None);
        result.Result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task GetMessages_clamps_take_and_orders_oldest_to_newest()
    {
        await using var db = CreateDb();
        var room = new ChatRoom { Id = Guid.NewGuid(), Slug = "general", Name = "General" };
        db.ChatRooms.Add(room);

        // Create 60 messages, ascending timestamps.
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 60; i++)
        {
            db.ChatMessages.Add(new ChatMessage
            {
                Id = Guid.NewGuid(),
                RoomId = room.Id,
                UserId = Guid.NewGuid(),
                UserName = "u",
                Text = $"m{i:D2}",
                CreatedAtUtc = start.AddSeconds(i)
            });
        }
        await db.SaveChangesAsync();

        var controller = new RoomsController(db, new RoomPresenceTracker());

        // ask for too many => clamps to 50
        var result = await controller.GetMessages(room.Id, take: 999, CancellationToken.None);
        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var payload = ok.Value.Should().BeAssignableTo<List<ChatMessageDto>>().Subject;

        payload.Should().HaveCount(50);
        payload.First().Text.Should().Be("m10"); // last 50 of 0..59 => 10..59
        payload.Last().Text.Should().Be("m59");
        payload.Should().BeInAscendingOrder(x => x.CreatedAtUtc);
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .EnableSensitiveDataLogging()
            .Options;

        return new AppDbContext(options);
    }
}


