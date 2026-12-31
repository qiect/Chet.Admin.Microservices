using Chet.Admin.Authorization.Contracts;
using Chet.Admin.Identity.Contracts;
using Chet.Admin.Organization.Application.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Chet.Admin.Organization.IntegrationTests;

public sealed class OrganizationApiFactory : WebApplicationFactory<Program>
{
    public const string TestIssuer = "Chet.Admin.Tests";

    public const string TestAudience = "Chet.Admin.Tests";

    public const string TestSecret = "integration-test-secret-key-at-least-32-characters";

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"chet-organization-tests-{Guid.NewGuid():N}.db");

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
                ["Messaging:Provider"] = "InMemory",
                ["Messaging:ServiceName"] = "organization",
                ["Messaging:Outbox:PollIntervalSeconds"] = "3600",
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IIdentityDirectoryClient>();
            services.RemoveAll<IAuthorizationAccessClient>();
            services.AddSingleton<IIdentityDirectoryClient, FakeIdentityDirectoryClient>();
            services.AddSingleton<IAuthorizationAccessClient, FakeAuthorizationAccessClient>();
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

    private sealed class FakeIdentityDirectoryClient : IIdentityDirectoryClient
    {
        public Task<UserBasicDto?> GetUserAsync(int userId, CancellationToken cancellationToken = default)
            => Task.FromResult<UserBasicDto?>(new UserBasicDto(userId, $"用户{userId}", $"user{userId}@example.com", null, userId == 1 ? 1 : 2));
    }

    private sealed class FakeAuthorizationAccessClient : IAuthorizationAccessClient
    {
        public Task<DataScopeDto> ResolveDataScopeAsync(int userId, int? departmentId, CancellationToken cancellationToken = default)
            => Task.FromResult(userId == 1
                ? new DataScopeDto(true, true, [])
                : new DataScopeDto(false, true, [2]));
    }
}
