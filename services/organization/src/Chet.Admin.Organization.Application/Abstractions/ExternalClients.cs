using Chet.Admin.Authorization.Contracts;
using Chet.Admin.Identity.Contracts;

namespace Chet.Admin.Organization.Application.Abstractions;

public interface IIdentityDirectoryClient
{
    Task<UserBasicDto?> GetUserAsync(int userId, CancellationToken cancellationToken = default);
}

public interface IAuthorizationAccessClient
{
    Task<DataScopeDto> ResolveDataScopeAsync(int userId, int? departmentId, CancellationToken cancellationToken = default);
}
