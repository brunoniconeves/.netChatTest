using Microsoft.EntityFrameworkCore;

namespace Chat.Api.Infrastructure.Persistence;

public interface IDbMigrator
{
    Task MigrateAsync(AppDbContext db, CancellationToken ct);
}

public sealed class EfCoreDbMigrator : IDbMigrator
{
    private readonly Func<AppDbContext, CancellationToken, Task> _migrate;

    public EfCoreDbMigrator()
        : this(static (db, ct) => db.Database.MigrateAsync(ct))
    {
    }

    internal EfCoreDbMigrator(Func<AppDbContext, CancellationToken, Task> migrate)
    {
        _migrate = migrate;
    }

    public Task MigrateAsync(AppDbContext db, CancellationToken ct)
        => _migrate(db, ct);
}


