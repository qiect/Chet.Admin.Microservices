using Chet.Admin.Authorization.Contracts;
using Chet.Admin.Identity.Application.Abstractions;
using Chet.Admin.Organization.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Chet.Admin.Identity.IntegrationTests;

public sealed class IdentityApiFactory : WebApplicationFactory<Program>
{
    public const string TestIssuer = "Chet.Admin.Tests";

    public const string TestAudience = "Chet.Admin.Tests";

    public const string TestSecret = "integration-test-secret-key-at-least-32-characters";

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"chet-identity-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_databasePath}",
                ["Jwt:Issuer"] = TestIssuer,
                ["Jwt:Audience"] = TestAudience,
                ["Jwt:SecretKey"] = TestSecret,
                ["AppSettings:Captcha:Enabled"] = "false",
                ["Messaging:Provider"] = "InMemory",
                ["Messaging:ServiceName"] = "identity",
                ["Messaging:Outbox:PollIntervalSeconds"] = "3600",
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IAuthorizationDirectoryClient>();
            services.RemoveAll<IOrganizationDirectoryClient>();
            services.AddSingleton<IAuthorizationDirectoryClient, FakeAuthorizationDirectoryClient>();
            services.AddSingleton<IOrganizationDirectoryClient, FakeOrganizationDirectoryClient>();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
        {
            return;
        }

        foreach (var suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            var path = _databasePath + suffix;
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
                // 忽略测试清理失败
            }
        }
    }

    private sealed class FakeAuthorizationDirectoryClient : IAuthorizationDirectoryClient
    {
        private static readonly RoleSummaryDto[] RoleList =
        [
            new(1, "admin", "超级管理员"),
            new(2, "user", "普通用户"),
        ];

        private static readonly string[] AdminPermissions =
        [
            "system:user:list",
            "system:user:create",
            "system:user:update",
            "system:user:delete",
            "system:online:list",
            "system:online:force-offline",
        ];

        private readonly Dictionary<int, List<int>> _userRoles = new()
        {
            [1] = [1],
            [2] = [2],
        };

        public Task<UserAccessDto> GetUserAccessAsync(int userId, CancellationToken cancellationToken = default)
        {
            var roleIds = SnapshotRoles(userId);
            var roles = RoleList.Where(r => roleIds.Contains(r.Id)).Select(r => r.Code).ToList();
            var permissions = roleIds.Contains(1) ? AdminPermissions.ToList() : new List<string>();
            return Task.FromResult(new UserAccessDto(roles, permissions));
        }

        public Task<List<RoleSummaryDto>> GetRolesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(RoleList.ToList());

        public Task<List<UserRolesDto>> GetUsersRolesAsync(IReadOnlyCollection<int> userIds, CancellationToken cancellationToken = default)
        {
            var result = userIds.Select(userId =>
            {
                var roleIds = SnapshotRoles(userId);
                return new UserRolesDto(userId, RoleList.Where(r => roleIds.Contains(r.Id)).ToList());
            }).ToList();
            return Task.FromResult(result);
        }

        public Task AssignUserRolesAsync(int userId, IReadOnlyCollection<int> roleIds, CancellationToken cancellationToken = default)
        {
            lock (_userRoles)
            {
                _userRoles[userId] = roleIds.ToList();
            }

            return Task.CompletedTask;
        }

        public Task RemoveUserRolesAsync(int userId, CancellationToken cancellationToken = default)
        {
            lock (_userRoles)
            {
                _userRoles.Remove(userId);
            }

            return Task.CompletedTask;
        }

        public Task<DataScopeDto> ResolveDataScopeAsync(int userId, int? departmentId, CancellationToken cancellationToken = default)
        {
            var roleIds = SnapshotRoles(userId);
            return Task.FromResult(roleIds.Contains(1)
                ? new DataScopeDto(true, true, [])
                : new DataScopeDto(false, true, []));
        }

        private List<int> SnapshotRoles(int userId)
        {
            lock (_userRoles)
            {
                return _userRoles.TryGetValue(userId, out var roles) ? [.. roles] : [];
            }
        }
    }

    private sealed class FakeOrganizationDirectoryClient : IOrganizationDirectoryClient
    {
        public Task<IReadOnlyList<DepartmentInternalDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default)
        {
            IReadOnlyList<DepartmentInternalDto> departments =
            [
                new(1, 0, "总公司", "HQ", true),
                new(2, 1, "技术部", "TECH", true),
            ];
            return Task.FromResult(departments);
        }
    }
}
