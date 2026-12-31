using Chet.Admin.Settings.Application;
using Chet.Admin.Settings.Application.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Chet.Admin.Settings.IntegrationTests;

public sealed class SettingsApiFactory : WebApplicationFactory<Program>
{
    public const string TestIssuer = "Chet.Admin.Tests";

    public const string TestAudience = "Chet.Admin.Tests";

    public const string TestSecret = "integration-test-secret-key-at-least-32-characters";

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"chet-settings-tests-{Guid.NewGuid():N}.db");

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
                ["Messaging:ServiceName"] = "settings",
                ["Messaging:Outbox:PollIntervalSeconds"] = "3600",
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDashboardClient>();
            services.AddSingleton<IDashboardClient, FakeDashboardClient>();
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

    private sealed class FakeDashboardClient : IDashboardClient
    {
        public Task<DashboardStatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DashboardStatsDto
            {
                UserCount = 10,
                RoleCount = 4,
                MenuCount = 30,
                DepartmentCount = 5,
                TodayLoginCount = 3,
                ActiveUserCount = 7,
            });

        public Task<DashboardTrendDto> GetTrendAsync(int days, CancellationToken cancellationToken = default)
            => Task.FromResult(new DashboardTrendDto
            {
                Items = Enumerable.Range(1, Math.Clamp(days, 1, 90))
                    .Select(day => new TrendItem { Date = $"01-{day:00}", RegisterCount = 0, LoginCount = day })
                    .ToList(),
            });

        public Task<List<RecentLogItem>> GetRecentLogsAsync(int count, CancellationToken cancellationToken = default)
            => Task.FromResult(Enumerable.Range(1, Math.Clamp(count, 1, 100))
                .Select(index => new RecentLogItem
                {
                    Id = index,
                    UserName = "超级管理员",
                    Action = "Create",
                    Module = "User",
                    Description = "用户管理 - 新增",
                    OperatedAt = DateTime.UtcNow.AddMinutes(-index),
                })
                .ToList());
    }
}
