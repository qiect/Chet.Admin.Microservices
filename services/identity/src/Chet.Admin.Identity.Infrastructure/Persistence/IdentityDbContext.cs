using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.Identity.Application;
using Chet.Admin.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Chet.Admin.Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext : ChetDbContext, IIdentityDbContext
{
    public IdentityDbContext(DbContextOptions<IdentityDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreatingCore(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Email).IsRequired().HasMaxLength(255);
            entity.Property(x => x.PasswordHash).IsRequired().HasMaxLength(256);
            entity.Property(x => x.RefreshToken).HasMaxLength(128);
            entity.Property(x => x.Avatar).HasMaxLength(500);
            entity.HasIndex(x => x.Email).IsUnique();
        });
    }
}

public sealed class IdentityDbContextFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseSqlite("Data Source=identity-design.db")
            .Options;
        return new IdentityDbContext(options);
    }
}
