using Chat.Api.Infrastructure.Identity;
using Chat.Api.Infrastructure.Persistence;
using Chat.Api.Infrastructure.Observability;
using Chat.Api.Infrastructure.Messaging;
using Chat.Api.Realtime;
using Chat.Api.Application.Throttling;
using MassTransit;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.HttpOverrides;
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

builder.Services.AddCors(options =>
{
    options.AddPolicy("spa", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
        if (origins.Length > 0)
        {
            policy.WithOrigins(origins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    });
});

builder.Services.AddMemoryCache(options => options.SizeLimit = 10_000);

builder.Services.Configure<ChatFloodOptions>(builder.Configuration.GetSection("RateLimiting:Chat"));
builder.Services.Configure<StockCommandOptions>(builder.Configuration.GetSection("RateLimiting:Stock"));
builder.Services.AddSingleton<SlidingWindowLimiter>();
builder.Services.AddSingleton<ChatFloodProtector>();
builder.Services.AddSingleton<StockCommandProtector>();

builder.Services.AddTransient<CorrelationIdMiddleware>();
builder.Services.AddTransient<GlobalExceptionHandlingMiddleware>();

builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection("RabbitMQ"));
builder.Services.AddSingleton<BotMessageDeduplicator>();
builder.Services.AddScoped<IOutboxPublisher, MassTransitOutboxPublisher>();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<StockQuoteMessageConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        var opt = context.GetRequiredService<Microsoft.Extensions.Options.IOptions<RabbitMqOptions>>().Value;
        cfg.Host(opt.Host, opt.VirtualHost, h =>
        {
            h.Username(opt.Username);
            h.Password(opt.Password);
        });

        // Stable message topology (exchange/entity names) for cross-service compatibility.
        cfg.Message<Shared.Contracts.Stock.StockCommandRequestedV1>(m => m.SetEntityName("stock-command-requested-v1"));
        cfg.Message<Shared.Contracts.Stock.StockQuoteMessageV1>(m => m.SetEntityName("stock-quote-message-v1"));

        // Standard retry policy for transient broker errors.
        cfg.UseMessageRetry(r => r.Intervals(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(10)));

        // Explicit receive endpoint names for stable queues.
        cfg.ReceiveEndpoint("stock-quote-message-v1", e =>
        {
            e.ConfigureConsumer<StockQuoteMessageConsumer>(context);
        });
    });
});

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
    // Use a dev-friendly cookie name on HTTP; use __Host- + Secure in production.
    if (builder.Environment.IsDevelopment())
    {
        options.Cookie.Name = "chat";
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    }
    else
    {
        options.Cookie.Name = "__Host-chat";
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    }
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.SlidingExpiration = true;
});

builder.Services.AddAuthorization();

// Background: migrate + seed rooms (dev-friendly)
builder.Services.AddSingleton<IDbMigrator, EfCoreDbMigrator>();
builder.Services.AddHostedService<MigrationsAndSeedHostedService>();
builder.Services.AddHostedService<OutboxDispatcherHostedService>();

// In-memory presence tracking (bounded by active rooms/connections)
builder.Services.AddSingleton<RoomPresenceTracker>();

// TODO: controllers, SignalR, health checks, rate limiting, MQ.

var app = builder.Build();

// If behind a reverse proxy (nginx/ingress), honor forwarded headers.
// Make sure your proxy sets X-Forwarded-Proto / X-Forwarded-For.
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

if (!app.Environment.IsDevelopment())
{
    app.Use(async (ctx, next) =>
    {
        // Basic security headers (safe defaults for an API).
        ctx.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
        ctx.Response.Headers.TryAdd("X-Frame-Options", "DENY");
        ctx.Response.Headers.TryAdd("Referrer-Policy", "no-referrer");
        ctx.Response.Headers.TryAdd("Permissions-Policy", "geolocation=(), microphone=(), camera=()");
        await next();
    });

    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<GlobalExceptionHandlingMiddleware>();
app.UseSerilogRequestLogging();

// Only enable CORS when configured (for cross-origin SPA). If SPA is reverse-proxied same-origin, leave it off.
if ((builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>()).Length > 0)
{
    app.UseCors("spa");
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat").RequireAuthorization();

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }))
    .AllowAnonymous();

app.Run();
