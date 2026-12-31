namespace Chet.Admin.Settings.Application.Contracts;

public class DictionaryCreateDto
{
    public string DictType { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public int Sort { get; set; }

    public bool IsEnabled { get; set; } = true;

    public string? Remark { get; set; }

    public int ParentId { get; set; }
}

public class DictionaryUpdateDto
{
    public string? DictType { get; set; }

    public string? Name { get; set; }

    public string? Value { get; set; }

    public string? Label { get; set; }

    public int? Sort { get; set; }

    public bool? IsEnabled { get; set; }

    public string? Remark { get; set; }

    public int? ParentId { get; set; }
}

public class DictionaryDto
{
    public int Id { get; set; }

    public string DictType { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public int Sort { get; set; }

    public bool IsEnabled { get; set; }

    public string? Remark { get; set; }

    public int ParentId { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class DictionaryItemDto
{
    public string Value { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;
}

public class DashboardStatsDto
{
    public int UserCount { get; set; }

    public int RoleCount { get; set; }

    public int MenuCount { get; set; }

    public int DepartmentCount { get; set; }

    public int TodayLoginCount { get; set; }

    public int ActiveUserCount { get; set; }
}

public class DashboardTrendDto
{
    public List<TrendItem> Items { get; set; } = [];
}

public class TrendItem
{
    public string Date { get; set; } = string.Empty;

    public int RegisterCount { get; set; }

    public int LoginCount { get; set; }
}

public class RecentLogItem
{
    public int Id { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public string Module { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateTime OperatedAt { get; set; }
}
