namespace Chat.Api.Api.Auth;

public sealed record RegisterRequest(string UserName, string Email, string Password);

public sealed record LoginRequest(string UserNameOrEmail, string Password);


