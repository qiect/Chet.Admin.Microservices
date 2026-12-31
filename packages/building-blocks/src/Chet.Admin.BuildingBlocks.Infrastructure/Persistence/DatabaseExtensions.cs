using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// 数据库迁移与 SQLite 目录准备辅助。
/// </summary>
public static class DatabaseExtensions
{
    /// <summary>
    /// 应用指定 DbContext 的已提交 migration；SQLite 文件目录不存在时自动创建。
    /// </summary>
    public static async Task ApplyMigrationsAsync<TDbContext>(this IServiceProvider services, CancellationToken cancellationToken = default)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TDbContext>();
        EnsureSqliteDirectory(dbContext.Database.GetConnectionString());
        await dbContext.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void EnsureSqliteDirectory(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
        if (!builder.TryGetValue("Data Source", out var value) || value is not string dataSource || string.IsNullOrWhiteSpace(dataSource))
        {
            return;
        }

        if (dataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase)
            || dataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            || dataSource.Contains("memory", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(dataSource));
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
