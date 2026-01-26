using Chat.Api.Infrastructure.Persistence;
using Chat.Api.Realtime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chat.Api.Api.Rooms;

[ApiController]
[Route("api/rooms")]
[Authorize]
public sealed class RoomsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly RoomPresenceTracker _presence;

    public RoomsController(AppDbContext db, RoomPresenceTracker presence)
    {
        _db = db;
        _presence = presence;
    }

    [HttpGet]
    public async Task<ActionResult<List<RoomListItemDto>>> List(CancellationToken ct)
    {
        var presence = _presence.SnapshotCounts();

        var roomCounts = await _db.ChatMessages
            .AsNoTracking()
            .GroupBy(m => m.RoomId)
            .Select(g => new { RoomId = g.Key, Count = g.LongCount() })
            .ToDictionaryAsync(x => x.RoomId, x => x.Count, ct);

        var rooms = await _db.ChatRooms
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new { r.Id, r.Name })
            .ToListAsync(ct);

        return Ok(
            rooms.Select(r => new RoomListItemDto(
                    r.Id,
                    r.Name,
                    ConnectedUsers: presence.GetValueOrDefault(r.Id, 0),
                    PersistedMessageCount: roomCounts.GetValueOrDefault(r.Id, 0)))
                .ToList());
    }

    [HttpGet("{roomId:guid}/messages")]
    public async Task<ActionResult<List<ChatMessageDto>>> GetMessages(
        [FromRoute] Guid roomId,
        [FromQuery] int take = 50,
        CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, 50);

        var exists = await _db.ChatRooms.AnyAsync(r => r.Id == roomId, ct);
        if (!exists)
        {
            return NotFound();
        }

        var last = await _db.ChatMessages
            .AsNoTracking()
            .Where(m => m.RoomId == roomId)
            .OrderByDescending(m => m.CreatedAtUtc)
            .Take(take)
            .Select(m => new ChatMessageDto(
                m.Id,
                m.RoomId,
                m.UserId,
                m.UserName,
                m.Text,
                m.CreatedAtUtc))
            .ToListAsync(ct);

        // UI wants oldest->newest order.
        last.Reverse();
        return Ok(last);
    }
}


