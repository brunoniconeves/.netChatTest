using System.Security.Claims;
using Chat.Api.Application.Throttling;
using Chat.Api.Domain.Entities;
using Chat.Api.Infrastructure.Persistence;
using Chat.Api.Realtime;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Chat.Tests.Realtime;

public sealed class ChatHubTests
{
    [Fact]
    public async Task SendMessage_whitespace_sends_system_notice()
    {
        await using var db = CreateDb();
        var roomId = await SeedRoom(db);

        var (hub, caller, _, _, _, _) = CreateHub(db, userId: Guid.NewGuid(), userName: "u1");

        await hub.SendMessage(roomId, "   ");

        caller.Verify(x => x.SystemNotice(roomId, "Message cannot be empty."), Times.Once);
    }

    [Fact]
    public async Task SendMessage_too_long_sends_system_notice()
    {
        await using var db = CreateDb();
        var roomId = await SeedRoom(db);

        var (hub, caller, _, _, _, _) = CreateHub(db, userId: Guid.NewGuid(), userName: "u1");

        await hub.SendMessage(roomId, new string('a', 501));

        caller.Verify(x => x.SystemNotice(roomId, "Message too long (max 500 characters)."), Times.Once);
    }

    [Fact]
    public async Task SendMessage_room_not_found_sends_system_notice()
    {
        await using var db = CreateDb();
        var roomId = Guid.NewGuid();

        var (hub, caller, _, _, _, _) = CreateHub(db, userId: Guid.NewGuid(), userName: "u1");

        await hub.SendMessage(roomId, "hello");

        caller.Verify(x => x.SystemNotice(roomId, "Room not found."), Times.Once);
    }

    [Fact]
    public async Task SendMessage_persists_user_message_and_broadcasts()
    {
        await using var db = CreateDb();
        var roomId = await SeedRoom(db);
        var userId = Guid.NewGuid();

        var (hub, _, groupClient, _, _, _) = CreateHub(db, userId, userName: "u1");

        await hub.SendMessage(roomId, "hello");

        var saved = await db.ChatMessages.SingleAsync(x => x.RoomId == roomId);
        saved.Text.Should().Be("hello");
        saved.UserId.Should().Be(userId);

        groupClient.Verify(
            x => x.MessageReceived(
                roomId,
                It.Is<RealtimeMessageDto>(m => m.AuthorType == "User" && m.Text == "hello" && m.UserId == userId)),
            Times.Once);
    }

    [Fact]
    public async Task SendMessage_stock_command_queues_outbox_and_does_not_persist_chat_message()
    {
        await using var db = CreateDb();
        var roomId = await SeedRoom(db);
        var userId = Guid.NewGuid();

        var (hub, caller, _, _, _, _) = CreateHub(db, userId, userName: "u1");

        await hub.SendMessage(roomId, "/stock=AAPL.US");

        (await db.ChatMessages.CountAsync()).Should().Be(0);
        (await db.OutboxMessages.CountAsync()).Should().Be(1);
        caller.Verify(x => x.SystemNotice(roomId, It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task JoinRoom_adds_to_group_and_updates_presence_and_broadcasts_stats()
    {
        await using var db = CreateDb();
        var roomId = await SeedRoom(db);

        var (hub, caller, groupClient, allClient, _, _) = CreateHub(db, userId: Guid.NewGuid(), userName: "u1");

        await hub.JoinRoom(roomId);

        allClient.Verify(x => x.RoomStatsUpdated(It.IsAny<List<RoomStatsDto>>()), Times.Once);
        caller.Verify(x => x.SystemNotice(It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        groupClient.Verify(x => x.OnlineUsersUpdated(roomId, It.IsAny<List<string>>()), Times.Once);
    }

    [Fact]
    public async Task JoinRoom_when_missing_sends_system_notice()
    {
        await using var db = CreateDb();
        var missingRoom = Guid.NewGuid();

        var (hub, caller, _, _, _, _) = CreateHub(db, userId: Guid.NewGuid(), userName: "u1");

        await hub.JoinRoom(missingRoom);

        caller.Verify(x => x.SystemNotice(missingRoom, "Room not found."), Times.Once);
    }

    [Fact]
    public async Task SendMessage_stock_command_denied_sends_reason()
    {
        await using var db = CreateDb();
        var roomId = await SeedRoom(db);

        // MaxCommands=0 will deny immediately
        var (hub, caller, _, _, _, _) = CreateHub(db, userId: Guid.NewGuid(), userName: "u1", stockMaxCommands: 0);

        await hub.SendMessage(roomId, "/stock=AAPL.US");

        caller.Verify(x => x.SystemNotice(roomId, "Too many stock requests. Please slow down."), Times.Once);
        (await db.OutboxMessages.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task SendMessage_stock_command_duplicate_sends_already_queued()
    {
        await using var db = CreateDb();
        var roomId = await SeedRoom(db);

        var (hub, caller, _, _, _, _) = CreateHub(db, userId: Guid.NewGuid(), userName: "u1", stockCooldownSeconds: 0);

        await hub.SendMessage(roomId, "/stock=AAPL.US");
        await hub.SendMessage(roomId, "/stock=AAPL.US");

        caller.Verify(x => x.SystemNotice(roomId, "Stock request already queued."), Times.Once);
        (await db.OutboxMessages.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task SendMessage_chat_flood_sends_notice()
    {
        await using var db = CreateDb();
        var roomId = await SeedRoom(db);

        var (hub, caller, _, _, _, _) = CreateHub(db, userId: Guid.NewGuid(), userName: "u1", chatMaxMessages: 1);

        await hub.SendMessage(roomId, "one");
        await hub.SendMessage(roomId, "two");

        caller.Verify(x => x.SystemNotice(roomId, "You're sending messages too fast. Please slow down."), Times.Once);
    }

    [Fact]
    public async Task OnDisconnected_removes_presence_for_joined_rooms()
    {
        await using var db = CreateDb();
        var roomId = await SeedRoom(db);

        var (hub, _, _, allClient, presence, _) = CreateHub(db, userId: Guid.NewGuid(), userName: "u1");

        await hub.JoinRoom(roomId);
        presence.GetConnectedUsers(roomId).Should().Be(1);

        await hub.OnDisconnectedAsync(null);

        presence.GetConnectedUsers(roomId).Should().Be(0);
        allClient.Verify(x => x.RoomStatsUpdated(It.IsAny<List<RoomStatsDto>>()), Times.AtLeastOnce);
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new AppDbContext(options);
    }

    private static async Task<Guid> SeedRoom(AppDbContext db)
    {
        var room = new ChatRoom { Id = Guid.NewGuid(), Slug = "general", Name = "General" };
        db.ChatRooms.Add(room);
        await db.SaveChangesAsync();
        return room.Id;
    }

    private static (ChatHub Hub, Mock<IChatHubClient> Caller, Mock<IChatHubClient> GroupClient, Mock<IChatHubClient> AllClient, RoomPresenceTracker Presence, Mock<IGroupManager> Groups)
        CreateHub(
            AppDbContext db,
            Guid userId,
            string userName,
            int chatMaxMessages = 100,
            int stockMaxCommands = 100,
            int stockCooldownSeconds = 0)
    {
        var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10_000 });
        var limiter = new SlidingWindowLimiter(cache);

        var chatFlood = new ChatFloodProtector(limiter, new TestOptionsMonitor<ChatFloodOptions>(new ChatFloodOptions
        {
            MaxMessages = chatMaxMessages,
            WindowSeconds = 10
        }));

        var stockLimiter = new StockCommandProtector(limiter, cache, new TestOptionsMonitor<StockCommandOptions>(new StockCommandOptions
        {
            MaxCommands = stockMaxCommands,
            WindowSeconds = 60,
            CooldownSecondsSameCode = stockCooldownSeconds,
            IdempotencyBucketSeconds = 10
        }));

        var presence = new RoomPresenceTracker();
        var hub = new ChatHub(db, presence, chatFlood, stockLimiter, new NullLogger<ChatHub>());

        var caller = new Mock<IChatHubClient>();
        var groupClient = new Mock<IChatHubClient>();
        var allClient = new Mock<IChatHubClient>();

        var clients = new Mock<IHubCallerClients<IChatHubClient>>();
        clients.SetupGet(x => x.Caller).Returns(caller.Object);
        clients.Setup(x => x.Group(It.IsAny<string>())).Returns(groupClient.Object);
        clients.SetupGet(x => x.All).Returns(allClient.Object);
        hub.Clients = clients.Object;

        var groups = new Mock<IGroupManager>();
        groups.Setup(x => x.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        groups.Setup(x => x.RemoveFromGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        hub.Groups = groups.Object;

        var httpCtx = new DefaultHttpContext();
        httpCtx.User = new ClaimsPrincipal(new ClaimsIdentity(
            new[]
            {
                new Claim("sub", userId.ToString("D")),
                new Claim(ClaimTypes.Name, userName)
            },
            "test"));

        hub.Context = new TestHubCallerContext("conn-1", httpCtx.User);

        return (hub, caller, groupClient, allClient, presence, groups);
    }

    private sealed class TestOptionsMonitor<T>(T current) : IOptionsMonitor<T>
    {
        public T CurrentValue => current;
        public T Get(string? name) => current;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    private sealed class TestHubCallerContext(string connectionId, ClaimsPrincipal user) : HubCallerContext
    {
        public override string ConnectionId => connectionId;
        public override string UserIdentifier => user.FindFirst("sub")?.Value ?? "";
        public override ClaimsPrincipal User => user;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() { }
    }
}


