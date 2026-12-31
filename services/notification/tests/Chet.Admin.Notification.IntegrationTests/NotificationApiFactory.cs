using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Chet.Admin.Notification.Application;

namespace Chet.Admin.Notification.IntegrationTests;

public sealed class NotificationApiFactory : WebApplicationFactory<Program>
{
    public const string TestIssuer = "Chet.Admin.Tests";

    public const string TestAudience = "Chet.Admin.Tests";

    public const string TestSecret = "integration-test-secret-key-at-least-32-characters";

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"chet-notification-tests-{Guid.NewGuid():N}.db");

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
                ["Messaging:ServiceName"] = "notification",
                ["Messaging:Outbox:PollIntervalSeconds"] = "3600",
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IIdentityUserClient>();
            services.AddSingleton<IIdentityUserClient>(new FakeIdentityUserClient());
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

    private sealed class FakeIdentityUserClient : IIdentityUserClient
    {
        public Task<string?> GetUserNameAsync(int userId, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>(userId == 1 ? "超级管理员" : $"用户{userId}");
    }
}
