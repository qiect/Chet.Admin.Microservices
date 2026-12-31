using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.Settings.Application.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Chet.Admin.Settings.Application.Services;

public sealed class DictionaryService
{
    private readonly ISettingsDbContext _dbContext;

    public DictionaryService(ISettingsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<DictionaryDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Dictionaries.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.DictionaryEntity), id);
        return ToDto(entity);
    }

    public async Task<List<DictionaryDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var items = await _dbContext.Dictionaries.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToListAsync(cancellationToken);
        return items.Select(ToDto).ToList();
    }

    public async Task<PagedResult<DictionaryDto>> GetPagedAsync(PagedRequest request, CancellationToken cancellationToken = default)
    {
        request.Normalize();
        var query = _dbContext.Dictionaries.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.DictType))
        {
            var dictType = request.DictType.Trim();
            query = query.Where(d => d.DictType == dictType);
        }

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(d => d.DictType.Contains(keyword) || d.Name.Contains(keyword) || d.Label.Contains(keyword) || d.Value.Contains(keyword));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(d => d.CreatedAt).Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<DictionaryDto>(items.Select(ToDto).ToList(), request.PageNumber, request.PageSize, total);
    }

    public async Task<List<DictionaryDto>> GetByDictTypeAsync(string dictType, CancellationToken cancellationToken = default)
    {
        var items = await _dbContext.Dictionaries.AsNoTracking().Where(d => d.DictType == dictType).OrderBy(d => d.Sort).ToListAsync(cancellationToken);
        return items.Select(ToDto).ToList();
    }

    public async Task<DictionaryDto> CreateAsync(DictionaryCreateDto dto, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var entity = new Domain.DictionaryEntity
        {
            DictType = dto.DictType.Trim(),
            Name = dto.Name.Trim(),
            Value = dto.Value,
            Label = dto.Label,
            Sort = dto.Sort,
            IsEnabled = dto.IsEnabled,
            Remark = dto.Remark,
            ParentId = dto.ParentId,
            CreatedAt = now,
            UpdatedAt = now,
        };
        _dbContext.Dictionaries.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task UpdateAsync(int id, DictionaryUpdateDto dto, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Dictionaries.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.DictionaryEntity), id);
        if (!string.IsNullOrWhiteSpace(dto.DictType))
        {
            entity.DictType = dto.DictType.Trim();
        }

        if (!string.IsNullOrWhiteSpace(dto.Name))
        {
            entity.Name = dto.Name.Trim();
        }

        if (dto.Value != null)
        {
            entity.Value = dto.Value;
        }

        if (dto.Label != null)
        {
            entity.Label = dto.Label;
        }

        entity.Sort = dto.Sort ?? entity.Sort;
        entity.IsEnabled = dto.IsEnabled ?? entity.IsEnabled;
        entity.Remark = dto.Remark ?? entity.Remark;
        entity.ParentId = dto.ParentId ?? entity.ParentId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Dictionaries.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.DictionaryEntity), id);
        _dbContext.Dictionaries.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<DictionaryItemDto>> GetItemsByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var parent = await _dbContext.Dictionaries.AsNoTracking()
            .FirstOrDefaultAsync(d => d.DictType == code && d.ParentId == 0, cancellationToken);
        if (parent is null)
        {
            return [];
        }

        return await _dbContext.Dictionaries.AsNoTracking()
            .Where(d => d.ParentId == parent.Id && d.IsEnabled)
            .OrderBy(d => d.Sort)
            .Select(d => new DictionaryItemDto { Value = d.Value, Label = d.Label })
            .ToListAsync(cancellationToken);
    }

    private static DictionaryDto ToDto(Domain.DictionaryEntity x) => new()
    {
        Id = x.Id,
        DictType = x.DictType,
        Name = x.Name,
        Value = x.Value,
        Label = x.Label,
        Sort = x.Sort,
        IsEnabled = x.IsEnabled,
        Remark = x.Remark,
        ParentId = x.ParentId,
        CreatedAt = x.CreatedAt,
    };
}

public sealed class DashboardService
{
    private readonly IDashboardClient _dashboardClient;

    public DashboardService(IDashboardClient dashboardClient)
    {
        _dashboardClient = dashboardClient;
    }

    public Task<DashboardStatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
        => _dashboardClient.GetStatsAsync(cancellationToken);

    public Task<DashboardTrendDto> GetTrendAsync(int days = 7, CancellationToken cancellationToken = default)
        => _dashboardClient.GetTrendAsync(days, cancellationToken);

    public Task<List<RecentLogItem>> GetRecentLogsAsync(int count = 10, CancellationToken cancellationToken = default)
        => _dashboardClient.GetRecentLogsAsync(count, cancellationToken);
}
