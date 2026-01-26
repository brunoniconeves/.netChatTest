using Chat.Api.Domain.Entities;
using Chat.Api.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Chat.Api.Infrastructure.Persistence;

public sealed class AppDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<ChatRoom> ChatRooms => Set<ChatRoom>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ChatRoom>(b =>
        {
            b.ToTable("chat_rooms");
            b.HasKey(x => x.Id);
            b.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            b.Property(x => x.Name).HasMaxLength(128).IsRequired();
            b.HasIndex(x => x.Slug).IsUnique();
        });

        builder.Entity<ChatMessage>(b =>
        {
            b.ToTable("chat_messages");
            b.HasKey(x => x.Id);
            b.Property(x => x.UserName).HasMaxLength(256).IsRequired();
            b.Property(x => x.Text).HasMaxLength(500).IsRequired();
            b.Property(x => x.CreatedAtUtc).IsRequired();

            b.HasOne(x => x.Room)
                .WithMany(r => r.Messages)
                .HasForeignKey(x => x.RoomId)
                .OnDelete(DeleteBehavior.Cascade);

            // Query pattern: last N messages in a room (descending). We'll fetch asc after take.
            b.HasIndex(x => new { x.RoomId, x.CreatedAtUtc });
        });

        builder.Entity<OutboxMessage>(b =>
        {
            b.ToTable("outbox_messages");
            b.HasKey(x => x.Id);
            b.Property(x => x.Type).HasMaxLength(128).IsRequired();
            b.Property(x => x.PayloadJson).IsRequired();
            b.Property(x => x.OccurredAtUtc).IsRequired();
            b.Property(x => x.CorrelationId).IsRequired();

            // Efficient polling for unsent messages.
            b.HasIndex(x => x.SentAtUtc);
            b.HasIndex(x => x.NextAttemptAtUtc);
            b.HasIndex(x => x.CorrelationId);
        });

        // Keep Identity tables in a consistent schema naming.
        builder.Entity<ApplicationUser>().ToTable("users");
        builder.Entity<IdentityRole<Guid>>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
    }
}


