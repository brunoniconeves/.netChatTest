namespace Chat.Api.Realtime;

public interface IChatHubClient
{
    Task RoomStatsUpdated(List<RoomStatsDto> rooms);

    Task MessageReceived(Guid roomId, RealtimeMessageDto message);

    Task SystemNotice(Guid roomId, string text);

    Task OnlineUsersUpdated(Guid roomId, List<string> users);
}

public sealed record RoomStatsDto(Guid RoomId, int ConnectedUsers);

public sealed record RealtimeMessageDto(
    Guid Id,
    Guid RoomId,
    Guid UserId,
    string UserName,
    string Text,
    DateTime CreatedAtUtc,
    string AuthorType); // "User" | "Bot" | "System"


