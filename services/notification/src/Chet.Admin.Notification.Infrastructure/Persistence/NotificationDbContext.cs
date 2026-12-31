using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.Notification.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Chet.Admin.Notification.Infrastructure.Persistence;

public sealed class NotificationDbContext : ChetDbContext, INotificationDbContext
{
    public NotificationDbContext(DbContextOptions<NotificationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Domain.Notification> Notifications => Set<Domain.Notification>();

    public DbSet<Domain.NotificationRecipient> NotificationRecipients => Set<Domain.NotificationRecipient>();

    protected override void OnModelCreatingCore(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Domain.Notification>(entity =>
        {
            entity.ToTable("notifications");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).IsRequired().HasMaxLength(200);
            entity.Property(x => x.Content).IsRequired().HasMaxLength(4000);
            entity.Property(x => x.Type).IsRequired().HasMaxLength(50);
            entity.Property(x => x.Priority).IsRequired().HasMaxLength(20);
        });

        modelBuilder.Entity<Domain.NotificationRecipient>(entity =>
        {
            entity.ToTable("notification_recipients");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.NotificationId, x.UserId }).IsUnique();
            entity.HasIndex(x => x.UserId);
        });
    }
}

public sealed class NotificationDbContextFactory : IDesignTimeDbContextFactory<NotificationDbContext>
{
    public NotificationDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<NotificationDbContext>()
            .UseSqlite("Data Source=notification-design.db")
            .Options;
        return new NotificationDbContext(options);
    }
}
