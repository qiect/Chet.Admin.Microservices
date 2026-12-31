using Chet.Admin.Authorization.Application;
using Chet.Admin.Identity.Contracts;
using Chet.Admin.Organization.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Chet.Admin.Authorization.IntegrationTests;

public sealed class AuthorizationApiFactory : WebApplicationFactory<Program>
{
    public const string TestIssuer = "Chet.Admin.Tests";

    public const string TestAudience = "Chet.Admin.Tests";

    public const string TestSecret = "integration-test-secret-key-at-least-32-characters";

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"chet-authorization-tests-{Guid.NewGuid():N}.db");

    public FakeIdentityTokenVersionClient TokenVersionClient { get; } = new();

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
                ["Messaging:ServiceName"] = "authorization",
                ["Messaging:Outbox:PollIntervalSeconds"] = "3600",
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IIdentityTokenVersionClient>();
            services.RemoveAll<IOrganizationDirectoryClient>();
            services.AddSingleton<IIdentityTokenVersionClient>(TokenVersionClient);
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

    public sealed class FakeIdentityTokenVersionClient : IIdentityTokenVersionClient
    {
        private int _bumpCount;

        public int BumpCount => _bumpCount;

        public Task BumpTokenVersionsAsync(BumpTokenVersionRequest request, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _bumpCount);
            return Task.CompletedTask;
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
                new(3, 1, "运营部", "OPS", true),
            ];
            return Task.FromResult(departments);
        }
    }
}
