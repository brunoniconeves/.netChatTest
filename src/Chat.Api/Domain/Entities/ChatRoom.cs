namespace Chat.Api.Domain.Entities;

public sealed class ChatRoom
{
    public Guid Id { get; set; }

    // Stable URL-friendly identifier (unique)
    public required string Slug { get; set; }

    public required string Name { get; set; }

    public List<ChatMessage> Messages { get; set; } = [];
}


