using Chat.Api.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Chat.Tests.Infrastructure.Persistence;

public sealed class EfCoreDbMigratorTests
{
    [Fact]
    public async Task MigrateAsync_invokes_delegate()
    {
        // Use shared in-memory store just to satisfy db instance creation.
        var root = new InMemoryDatabaseRoot();
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"), root)
            .Options;

        await using var db = new AppDbContext(opts);

        var called = false;
        var migrator = new EfCoreDbMigrator((_, _) =>
        {
            called = true;
            return Task.CompletedTask;
        });

        await migrator.MigrateAsync(db, CancellationToken.None);

        called.Should().BeTrue();
    }
}


