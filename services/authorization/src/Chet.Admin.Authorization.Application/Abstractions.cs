using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.BuildingBlocks.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace Chet.Admin.Authorization.Application;

public interface IAuthorizationDbContext : IUnitOfWork
{
    DbSet<Domain.Role> Roles { get; }

    DbSet<Domain.Menu> Menus { get; }

    DbSet<Domain.RoleMenu> RoleMenus { get; }

    DbSet<Domain.UserRole> UserRoles { get; }

    DbSet<Domain.RoleDataScopeDept> RoleDataScopeDepts { get; }
}

public interface IOrganizationDirectoryClient
{
    Task<IReadOnlyList<Chet.Admin.Organization.Contracts.DepartmentInternalDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default);
}

public interface IIdentityTokenVersionClient
{
    Task BumpTokenVersionsAsync(Chet.Admin.Identity.Contracts.BumpTokenVersionRequest request, CancellationToken cancellationToken = default);
}
