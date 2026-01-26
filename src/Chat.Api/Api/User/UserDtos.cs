namespace Chat.Api.Api.User;

public sealed record CurrentUserResponse(Guid UserId, string UserName, string? Email);


