using Chet.Admin.Authorization.Contracts;
using Chet.Admin.Identity.Domain;
using Chet.Admin.Organization.Contracts;

namespace Chet.Admin.Identity.Application.Abstractions;

public interface IPasswordService
{
    string Hash(string password);

    bool Verify(string password, string hash);

    void Validate(string password);

    bool IsPasswordChangeRequired(User user);
}

public interface ITokenService
{
    int RefreshTokenDays { get; }

    string CreateAccessToken(User user, UserAccessDto access, bool mustChangePassword = false);

    string GenerateRefreshToken();

    string HashRefreshToken(string refreshToken);

    int? GetUserIdFromExpiredToken(string accessToken);
}

public interface IAuthorizationDirectoryClient
{
    Task<UserAccessDto> GetUserAccessAsync(int userId, CancellationToken cancellationToken = default);

    Task<List<RoleSummaryDto>> GetRolesAsync(CancellationToken cancellationToken = default);

    Task<List<UserRolesDto>> GetUsersRolesAsync(IReadOnlyCollection<int> userIds, CancellationToken cancellationToken = default);

    Task AssignUserRolesAsync(int userId, IReadOnlyCollection<int> roleIds, CancellationToken cancellationToken = default);

    Task RemoveUserRolesAsync(int userId, CancellationToken cancellationToken = default);

    Task<DataScopeDto> ResolveDataScopeAsync(int userId, int? departmentId, CancellationToken cancellationToken = default);
}

public interface IOrganizationDirectoryClient
{
    Task<IReadOnlyList<DepartmentInternalDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default);
}
