using Chet.Admin.Authorization.Contracts;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Chet.Admin.Audit.Application;

public interface IAuditDbContext : IUnitOfWork
{
    DbSet<Domain.AuditLog> AuditLogs { get; }
}

public interface IIdentityDirectoryClient
{
    Task<UserBasicDto?> GetUserBasicAsync(int userId, CancellationToken cancellationToken = default);

    Task<List<int>> GetUserIdsByFilterAsync(UserIdFilterRequest request, CancellationToken cancellationToken = default);
}

public interface IAuthorizationScopeClient
{
    Task<DataScopeDto> ResolveDataScopeAsync(int userId, int? departmentId, CancellationToken cancellationToken = default);
}
