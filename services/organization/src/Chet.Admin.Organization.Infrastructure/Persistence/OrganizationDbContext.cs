using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.Organization.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Chet.Admin.Organization.Infrastructure.Persistence;

public sealed class OrganizationDbContext : ChetDbContext, IOrganizationDbContext
{
    public OrganizationDbContext(DbContextOptions<OrganizationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Domain.Department> Departments => Set<Domain.Department>();

    protected override void OnModelCreatingCore(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Domain.Department>(entity =>
        {
            entity.ToTable("departments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Code).IsRequired().HasMaxLength(50);
            entity.Property(x => x.Leader).HasMaxLength(100);
            entity.Property(x => x.Phone).HasMaxLength(50);
            entity.Property(x => x.Email).HasMaxLength(255);
            entity.HasIndex(x => x.Code).IsUnique();
        });
    }
}

public sealed class OrganizationDbContextFactory : IDesignTimeDbContextFactory<OrganizationDbContext>
{
    public OrganizationDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseSqlite("Data Source=organization-design.db")
            .Options;
        return new OrganizationDbContext(options);
    }
}
