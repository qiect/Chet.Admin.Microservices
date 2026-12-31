using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.Settings.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Chet.Admin.Settings.Infrastructure.Persistence;

public sealed class SettingsDbContext : ChetDbContext, ISettingsDbContext
{
    public SettingsDbContext(DbContextOptions<SettingsDbContext> options)
        : base(options)
    {
    }

    public DbSet<Domain.DictionaryEntity> Dictionaries => Set<Domain.DictionaryEntity>();

    protected override void OnModelCreatingCore(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Domain.DictionaryEntity>(entity =>
        {
            entity.ToTable("dictionaries");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DictType).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Value).IsRequired().HasMaxLength(255);
            entity.Property(x => x.Label).IsRequired().HasMaxLength(255);
            entity.Property(x => x.Remark).HasMaxLength(500);
        });
    }
}

public sealed class SettingsDbContextFactory : IDesignTimeDbContextFactory<SettingsDbContext>
{
    public SettingsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SettingsDbContext>()
            .UseSqlite("Data Source=settings-design.db")
            .Options;
        return new SettingsDbContext(options);
    }
}
