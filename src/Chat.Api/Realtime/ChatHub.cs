using Chat.Api.Application.Stock;
using Chat.Api.Application.Throttling;
using Chat.Api.Domain.Entities;
using Chat.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Stock;

namespace Chat.Api.Realtime;

[Authorize]
public sealed class ChatHub : Hub<IChatHubClient>
{
    private readonly AppDbContext _db;
    private readonly RoomPresenceTracker _presence;
    private readonly ChatFloodProtector _chatFlood;
    private readonly StockCommandProtector _stockLimiter;
    private readonly ILogger<ChatHub> _logger;

    private const string JoinedRoomsKey = "joinedRooms";

    public ChatHub(
        AppDbContext db,
        RoomPresenceTracker presence,
        ChatFloodProtector chatFlood,
        StockCommandProtector stockLimiter,
        ILogger<ChatHub> logger)
    {
        _db = db;
        _presence = presence;
        _chatFlood = chatFlood;
        _stockLimiter = stockLimiter;
        _logger = logger;
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var joined = GetJoinedRooms().ToList();
        foreach (var roomId in joined)
        {
            _presence.Remove(roomId, Context.ConnectionId);
            await BroadcastOnlineUsers(roomId);
        }

        await BroadcastRoomStats();
        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinRoom(Guid roomId)
    {
        var exists = await _db.ChatRooms.AsNoTracking().AnyAsync(r => r.Id == roomId);
        if (!exists)
        {
            await Clients.Caller.SystemNotice(roomId, "Room not found.");
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(roomId));
        TrackJoin(roomId);

        var userId = TryGetUserId();
        var userName = Context.User?.Identity?.Name ?? "unknown";
        _presence.Add(roomId, Context.ConnectionId, userId, userName);
        await BroadcastRoomStats();
        await BroadcastOnlineUsers(roomId);
    }

    public async Task LeaveRoom(Guid roomId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(roomId));
        TrackLeave(roomId);

        _presence.Remove(roomId, Context.ConnectionId);
        await BroadcastRoomStats();
        await BroadcastOnlineUsers(roomId);
    }

    public Task<List<string>> GetOnlineUsers(Guid roomId)
        => Task.FromResult(_presence.GetOnlineUsers(roomId).ToList());

    public async Task SendMessage(Guid roomId, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            await Clients.Caller.SystemNotice(roomId, "Message cannot be empty.");
            return;
        }

        text = text.Trim();
        if (text.Length > 500)
        {
            await Clients.Caller.SystemNotice(roomId, "Message too long (max 500 characters).");
            return;
        }

        // Basic room existence check; we’ll also gate in JoinRoom.
        var exists = await _db.ChatRooms.AsNoTracking().AnyAsync(r => r.Id == roomId);
        if (!exists)
        {
            await Clients.Caller.SystemNotice(roomId, "Room not found.");
            return;
        }

        var now = DateTime.UtcNow;

        if (StockCommandParser.TryParse(text, out var stockCode))
        {
            var userIdForStock = TryGetUserId();
            var decision = _stockLimiter.Decide(userIdForStock, stockCode, now);
            if (!decision.Allowed)
            {
                await Clients.Caller.SystemNotice(roomId, decision.Reason ?? "Stock request denied.");
                return;
            }

            // Idempotency: don't create duplicate outbox entries for the same bucketed command.
            if (decision.IsDuplicate)
            {
                await Clients.Caller.SystemNotice(roomId, "Stock request already queued.");
                return;
            }

            // Queue to Outbox (not persisted as ChatMessage).
            // MQ dispatcher will publish later; if MQ is down, command remains queued.
            var requestedByUserName = Context.User?.Identity?.Name ?? "unknown";
            var payload = new StockCommandRequestedV1(
                RoomId: roomId,
                StockCode: stockCode,
                RequestedByUserId: userIdForStock,
                RequestedByUserName: requestedByUserName,
                RequestedAtUtc: now,
                CorrelationId: decision.CorrelationId);

            _db.OutboxMessages.Add(new Domain.Entities.OutboxMessage
            {
                Id = Guid.NewGuid(),
                CorrelationId = decision.CorrelationId,
                OccurredAtUtc = now,
                Type = typeof(StockCommandRequestedV1).FullName!,
                PayloadJson = System.Text.Json.JsonSerializer.Serialize(payload, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)),
                NextAttemptAtUtc = now
            });
            await _db.SaveChangesAsync();

            await Clients.Caller.SystemNotice(
                roomId,
                decision.IsDuplicate
                    ? "Stock request already queued."
                    : "Stock request queued.");

            return;
        }

        var userId = TryGetUserId();
        if (!_chatFlood.Allow(userId, roomId, now))
        {
            await Clients.Caller.SystemNotice(roomId, "You're sending messages too fast. Please slow down.");
            return;
        }

        // Persist ONLY user messages.
        var userName = Context.User?.Identity?.Name ?? "unknown";

        var msg = new ChatMessage
        {
            Id = Guid.NewGuid(),
            RoomId = roomId,
            UserId = userId,
            UserName = userName,
            Text = text,
            CreatedAtUtc = now
        };

        _db.ChatMessages.Add(msg);
        await _db.SaveChangesAsync();

        await Clients.Group(GroupName(roomId)).MessageReceived(
            roomId,
            new RealtimeMessageDto(
                msg.Id,
                msg.RoomId,
                msg.UserId,
                msg.UserName,
                msg.Text,
                msg.CreatedAtUtc,
                AuthorType: "User"));
    }

    private async Task BroadcastRoomStats()
    {
        var snapshot = _presence.SnapshotCounts();
        var payload = snapshot.Select(kvp => new RoomStatsDto(kvp.Key, kvp.Value)).ToList();
        await Clients.All.RoomStatsUpdated(payload);
    }

    private Task BroadcastOnlineUsers(Guid roomId)
    {
        var users = _presence.GetOnlineUsers(roomId).ToList();
        return Clients.Group(GroupName(roomId)).OnlineUsersUpdated(roomId, users);
    }

    private static string GroupName(Guid roomId) => $"room:{roomId:D}";

    private Guid TryGetUserId()
    {
        var userId = Context.User?.FindFirst("sub")?.Value ?? Context.User?.FindFirst("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier")?.Value;
        return Guid.TryParse(userId, out var parsed) ? parsed : Guid.Empty;
    }

    private HashSet<Guid> GetJoinedRooms()
    {
        if (!Context.Items.TryGetValue(JoinedRoomsKey, out var existing) || existing is not HashSet<Guid> set)
        {
            set = new HashSet<Guid>();
            Context.Items[JoinedRoomsKey] = set;
        }

        return set;
    }

    private void TrackJoin(Guid roomId)
    {
        GetJoinedRooms().Add(roomId);
    }

    private void TrackLeave(Guid roomId)
    {
        GetJoinedRooms().Remove(roomId);
    }
}


