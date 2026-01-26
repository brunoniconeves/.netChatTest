namespace Chat.Api.Domain.Entities;

public sealed class ChatMessage
{
    public Guid Id { get; set; }

    public Guid RoomId { get; set; }
    public ChatRoom? Room { get; set; }

    public Guid UserId { get; set; }
    public required string UserName { get; set; }

    public required string Text { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}


