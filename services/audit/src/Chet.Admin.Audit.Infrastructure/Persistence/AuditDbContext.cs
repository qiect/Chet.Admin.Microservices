using Chet.Admin.Audit.Application;
using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Chet.Admin.Audit.Infrastructure.Persistence;

public sealed class AuditDbContext : ChetDbContext, IAuditDbContext
{
    public AuditDbContext(DbContextOptions<AuditDbContext> options)
        : base(options)
    {
    }

    public DbSet<Domain.AuditLog> AuditLogs => Set<Domain.AuditLog>();

    protected override void OnModelCreatingCore(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Domain.AuditLog>(entity =>
        {
            entity.ToTable("audit_logs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.UserName).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Action).IsRequired().HasMaxLength(50);
            entity.Property(x => x.Module).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Description).IsRequired().HasMaxLength(500);
            entity.Property(x => x.TargetId).HasMaxLength(100);
            entity.Property(x => x.HttpMethod).IsRequired().HasMaxLength(20);
            entity.Property(x => x.RequestPath).IsRequired().HasMaxLength(500);
            entity.Property(x => x.RequestData).HasMaxLength(4000);
            entity.Property(x => x.ClientIp).IsRequired().HasMaxLength(100);
            entity.Property(x => x.UserAgent).HasMaxLength(500);
            entity.HasIndex(x => x.OperatedAt);
            entity.HasIndex(x => x.UserId);
        });
    }
}

public sealed class AuditDbContextFactory : IDesignTimeDbContextFactory<AuditDbContext>
{
    public AuditDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AuditDbContext>()
            .UseSqlite("Data Source=audit-design.db")
            .Options;
        return new AuditDbContext(options);
    }
}
