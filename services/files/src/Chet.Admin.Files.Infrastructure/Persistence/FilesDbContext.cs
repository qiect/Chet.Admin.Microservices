using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.Files.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Chet.Admin.Files.Infrastructure.Persistence;

public sealed class FilesDbContext : ChetDbContext, IFilesDbContext
{
    public FilesDbContext(DbContextOptions<FilesDbContext> options)
        : base(options)
    {
    }

    public DbSet<Domain.FileEntity> Files => Set<Domain.FileEntity>();

    protected override void OnModelCreatingCore(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Domain.FileEntity>(entity =>
        {
            entity.ToTable("files");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FileName).IsRequired().HasMaxLength(255);
            entity.Property(x => x.StoredName).IsRequired().HasMaxLength(100);
            entity.Property(x => x.FilePath).IsRequired().HasMaxLength(500);
            entity.Property(x => x.ContentType).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Description).HasMaxLength(500);
            entity.HasIndex(x => x.StoredName).IsUnique();
            entity.HasIndex(x => x.CreatedAt);
        });
    }
}

public sealed class FilesDbContextFactory : IDesignTimeDbContextFactory<FilesDbContext>
{
    public FilesDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<FilesDbContext>()
            .UseSqlite("Data Source=files-design.db")
            .Options;
        return new FilesDbContext(options);
    }
}
