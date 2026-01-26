using Chat.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chat.Api.Infrastructure.Persistence;

/// <summary>
/// Applies EF migrations and seeds baseline rooms. Uses EF migrations (no EnsureCreated).
/// In production you may want to disable auto-migrate and run migrations out-of-band.
/// </summary>
public sealed class MigrationsAndSeedHostedService : IHostedService
{
    private readonly IDbMigrator _migrator;
    private readonly IServiceProvider _services;
    private readonly ILogger<MigrationsAndSeedHostedService> _logger;
    private readonly IHostEnvironment _env;

    public MigrationsAndSeedHostedService(
        IDbMigrator migrator,
        IServiceProvider services,
        ILogger<MigrationsAndSeedHostedService> logger,
        IHostEnvironment env)
    {
        _migrator = migrator;
        _services = services;
        _logger = logger;
        _env = env;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // Default: auto-migrate in Development; off elsewhere unless explicitly enabled.
        var autoMigrate = _env.IsDevelopment() ||
                          string.Equals(
                              Environment.GetEnvironmentVariable("CHAT_API_AUTO_MIGRATE"),
                              "true",
                              StringComparison.OrdinalIgnoreCase);

        if (!autoMigrate)
        {
            _logger.LogInformation("Auto-migrate disabled (set CHAT_API_AUTO_MIGRATE=true to enable).");
            return;
        }

        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        _logger.LogInformation("Applying EF Core migrations...");
        await _migrator.MigrateAsync(db, cancellationToken);

        // Seed a few baseline rooms (idempotent).
        var seedRooms = new[]
        {
            new { Slug = "general", Name = "General" },
            new { Slug = "random", Name = "Random" },
            new { Slug = "stocks", Name = "Stocks" }
        };

        foreach (var r in seedRooms)
        {
            var exists = await db.ChatRooms.AnyAsync(x => x.Slug == r.Slug, cancellationToken);
            if (!exists)
            {
                db.ChatRooms.Add(new ChatRoom
                {
                    Id = Guid.NewGuid(),
                    Slug = r.Slug,
                    Name = r.Name
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Migrations applied and rooms seeded.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}


