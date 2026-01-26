using Chat.Api.Infrastructure.Identity;
using Chat.Api.Infrastructure.Persistence;
using Chat.Api.Infrastructure.Observability;
using Chat.Api.Realtime;
using Chat.Api.Application.Throttling;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Logging (structured)
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateLogger();
builder.Host.UseSerilog();

builder.Services.AddControllers();
builder.Services.AddSignalR(options =>
{
    // Abuse safeguards (server-side caps)
    options.MaximumReceiveMessageSize = 16 * 1024;
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
    options.KeepAliveInterval = TimeSpan.FromSeconds(15);
});

builder.Services.AddMemoryCache(options => options.SizeLimit = 10_000);

builder.Services.Configure<ChatFloodOptions>(builder.Configuration.GetSection("RateLimiting:Chat"));
builder.Services.Configure<StockCommandOptions>(builder.Configuration.GetSection("RateLimiting:Stock"));
builder.Services.AddSingleton<SlidingWindowLimiter>();
builder.Services.AddSingleton<ChatFloodProtector>();
builder.Services.AddSingleton<StockCommandProtector>();

builder.Services.AddTransient<CorrelationIdMiddleware>();
builder.Services.AddTransient<GlobalExceptionHandlingMiddleware>();

// Persistence + Identity
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Missing connection string. Set ConnectionStrings:Default (or env var ConnectionStrings__Default).");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services
    .AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "__Host-chat";
    options.Cookie.HttpOnly = true;
    // In docker-compose we run behind same-origin Nginx; Secure is still correct for prod.
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.SlidingExpiration = true;
});

builder.Services.AddAuthorization();

// Background: migrate + seed rooms (dev-friendly)
builder.Services.AddHostedService<MigrationsAndSeedHostedService>();

// In-memory presence tracking (bounded by active rooms/connections)
builder.Services.AddSingleton<RoomPresenceTracker>();

// TODO: controllers, SignalR, health checks, rate limiting, MQ.

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<GlobalExceptionHandlingMiddleware>();
app.UseSerilogRequestLogging();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat").RequireAuthorization();

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }))
    .AllowAnonymous();

app.Run();
