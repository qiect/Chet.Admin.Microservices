using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Chet.Admin.Settings.Application;

public interface ISettingsDbContext : IUnitOfWork
{
    DbSet<Domain.DictionaryEntity> Dictionaries { get; }
}

public interface IDashboardClient
{
    Task<Contracts.DashboardStatsDto> GetStatsAsync(CancellationToken cancellationToken = default);

    Task<Contracts.DashboardTrendDto> GetTrendAsync(int days, CancellationToken cancellationToken = default);

    Task<List<Contracts.RecentLogItem>> GetRecentLogsAsync(int count, CancellationToken cancellationToken = default);
}
