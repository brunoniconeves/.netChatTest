using Chat.Api.Infrastructure.Persistence;
using Chat.Api.Realtime;
using Chat.Api.Application.Rooms;
using Chat.Api.Domain.Entities;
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

    [HttpGet("{roomId:guid}")]
    public async Task<ActionResult<RoomDetailsDto>> GetRoom([FromRoute] Guid roomId, CancellationToken ct)
    {
        var room = await _db.ChatRooms.AsNoTracking()
            .Where(r => r.Id == roomId)
            .Select(r => new { r.Id, r.Name, r.Slug })
            .SingleOrDefaultAsync(ct);

        if (room is null)
        {
            return NotFound();
        }

        var msgCount = await _db.ChatMessages.AsNoTracking()
            .Where(m => m.RoomId == roomId)
            .LongCountAsync(ct);

        return Ok(new RoomDetailsDto(
            room.Id,
            room.Name,
            room.Slug,
            ConnectedUsers: _presence.GetConnectedUsers(roomId),
            PersistedMessageCount: msgCount));
    }

    [HttpPost]
    public async Task<ActionResult<RoomListItemDto>> Create([FromBody] CreateRoomRequest request, CancellationToken ct)
    {
        if (request is null)
        {
            return BadRequest(new ProblemDetails { Title = "Room name is required." });
        }

        var name = (request.Name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return BadRequest(new ProblemDetails { Title = "Room name is required." });
        }

        if (name.Length > 128)
        {
            return BadRequest(new ProblemDetails { Title = "Room name is too long (max 128 characters)." });
        }

        if (!RoomSlugifier.TrySlugify(name, out var baseSlug))
        {
            return BadRequest(new ProblemDetails { Title = "Invalid room name." });
        }

        // Ensure unique slug (best-effort; unique index is final guard).
        var slug = baseSlug;
        for (var i = 2; i <= 50; i++)
        {
            var exists = await _db.ChatRooms.AsNoTracking().AnyAsync(r => r.Slug == slug, ct);
            if (!exists)
            {
                break;
            }

            // suffix within 64 chars
            var suffix = $"-{i}";
            var maxBaseLen = Math.Max(1, RoomSlugifier.MaxSlugLength - suffix.Length);
            var trimmedBase = baseSlug.Length > maxBaseLen ? baseSlug[..maxBaseLen].Trim('-') : baseSlug;
            slug = $"{trimmedBase}{suffix}";
        }

        if (await _db.ChatRooms.AsNoTracking().AnyAsync(r => r.Slug == slug, ct))
        {
            return Conflict(new ProblemDetails { Title = "Could not generate a unique room slug." });
        }

        var room = new ChatRoom
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug
        };

        _db.ChatRooms.Add(room);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Most likely unique slug violation in a race.
            return Conflict(new ProblemDetails { Title = "Room already exists." });
        }

        var dto = new RoomListItemDto(room.Id, room.Name, ConnectedUsers: 0, PersistedMessageCount: 0);
        return Created($"/api/rooms/{room.Id}", dto);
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


