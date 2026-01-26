namespace Chat.Api.Api.Rooms;

public sealed record RoomListItemDto(
    Guid Id,
    string Name,
    int ConnectedUsers,
    long PersistedMessageCount);

public sealed record CreateRoomRequest(string Name);

public sealed record RoomDetailsDto(
    Guid Id,
    string Name,
    string Slug,
    int ConnectedUsers,
    long PersistedMessageCount);

public sealed record ChatMessageDto(
    Guid Id,
    Guid RoomId,
    Guid UserId,
    string UserName,
    string Text,
    DateTime CreatedAtUtc);


