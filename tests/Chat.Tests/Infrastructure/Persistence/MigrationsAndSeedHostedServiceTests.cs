using Chat.Api.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Chat.Tests.Infrastructure.Persistence;

public sealed class MigrationsAndSeedHostedServiceTests
{
    [Fact]
    public async Task StartAsync_does_nothing_when_auto_migrate_disabled()
    {
        var root = new InMemoryDatabaseRoot();
        var dbName = Guid.NewGuid().ToString("N");
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName, root));
        var sp = services.BuildServiceProvider();

        var migrator = new ThrowingMigrator();
        var env = new FakeEnv(isDevelopment: false);

        var svc = new MigrationsAndSeedHostedService(migrator, sp, new NullLogger<MigrationsAndSeedHostedService>(), env);
        Environment.SetEnvironmentVariable("CHAT_API_AUTO_MIGRATE", "false");

        await svc.StartAsync(CancellationToken.None);

        var db = sp.GetRequiredService<AppDbContext>();
        (await db.ChatRooms.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task StartAsync_seeds_rooms_idempotently_when_enabled()
    {
        var root = new InMemoryDatabaseRoot();
        var dbName = Guid.NewGuid().ToString("N");
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName, root));
        var sp = services.BuildServiceProvider();

        var migrator = new NoopMigrator();
        var env = new FakeEnv(isDevelopment: true);
        Environment.SetEnvironmentVariable("CHAT_API_AUTO_MIGRATE", null);

        var svc = new MigrationsAndSeedHostedService(migrator, sp, new NullLogger<MigrationsAndSeedHostedService>(), env);

        await svc.StartAsync(CancellationToken.None);
        await svc.StartAsync(CancellationToken.None);

        var db = sp.GetRequiredService<AppDbContext>();
        var slugs = await db.ChatRooms.Select(x => x.Slug).ToListAsync();
        slugs.Should().BeEquivalentTo(new[] { "general", "random", "stocks" });
    }

    private sealed class NoopMigrator : IDbMigrator
    {
        public Task MigrateAsync(AppDbContext db, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class ThrowingMigrator : IDbMigrator
    {
        public Task MigrateAsync(AppDbContext db, CancellationToken ct) => throw new InvalidOperationException("Should not migrate");
    }

    private sealed class FakeEnv(bool isDevelopment) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = isDevelopment ? Environments.Development : Environments.Production;
        public string ApplicationName { get; set; } = "Chat.Api";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}


