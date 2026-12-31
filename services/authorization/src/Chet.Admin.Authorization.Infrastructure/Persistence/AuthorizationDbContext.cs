using Chet.Admin.Authorization.Application;
using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Chet.Admin.Authorization.Infrastructure.Persistence;

public sealed class AuthorizationDbContext : ChetDbContext, IAuthorizationDbContext
{
    public AuthorizationDbContext(DbContextOptions<AuthorizationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Domain.Role> Roles => Set<Domain.Role>();

    public DbSet<Domain.Menu> Menus => Set<Domain.Menu>();

    public DbSet<Domain.RoleMenu> RoleMenus => Set<Domain.RoleMenu>();

    public DbSet<Domain.UserRole> UserRoles => Set<Domain.UserRole>();

    public DbSet<Domain.RoleDataScopeDept> RoleDataScopeDepts => Set<Domain.RoleDataScopeDept>();

    protected override void OnModelCreatingCore(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Domain.Role>(entity =>
        {
            entity.ToTable("roles");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).IsRequired().HasMaxLength(50);
            entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Description).HasMaxLength(500);
            entity.Property(x => x.DataScope).IsRequired().HasMaxLength(20);
            entity.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<Domain.Menu>(entity =>
        {
            entity.ToTable("menus");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Path).IsRequired().HasMaxLength(255);
            entity.Property(x => x.Component).HasMaxLength(255);
            entity.Property(x => x.Redirect).HasMaxLength(255);
            entity.Property(x => x.Icon).HasMaxLength(100);
            entity.Property(x => x.Type).IsRequired().HasMaxLength(20);
            entity.Property(x => x.Permission).HasMaxLength(100);
            entity.Property(x => x.Description).HasMaxLength(500);
        });

        modelBuilder.Entity<Domain.RoleMenu>(entity =>
        {
            entity.ToTable("role_menus");
            entity.HasKey(x => new { x.RoleId, x.MenuId });
        });

        modelBuilder.Entity<Domain.UserRole>(entity =>
        {
            entity.ToTable("user_roles");
            entity.HasKey(x => new { x.UserId, x.RoleId });
            entity.HasIndex(x => x.UserId);
        });

        modelBuilder.Entity<Domain.RoleDataScopeDept>(entity =>
        {
            entity.ToTable("role_data_scope_depts");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.RoleId, x.DepartmentId }).IsUnique();
        });
    }
}

public sealed class AuthorizationDbContextFactory : IDesignTimeDbContextFactory<AuthorizationDbContext>
{
    public AuthorizationDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AuthorizationDbContext>()
            .UseSqlite("Data Source=authorization-design.db")
            .Options;
        return new AuthorizationDbContext(options);
    }
}
