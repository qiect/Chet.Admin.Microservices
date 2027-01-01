namespace Chet.Admin.Settings.Application.Contracts;

/// <summary>
/// 创建字典项请求。
/// </summary>
public class DictionaryCreateDto
{
    /// <summary>字典类型编码。</summary>
    public string DictType { get; set; } = string.Empty;

    /// <summary>字典名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>字典值。</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>显示标签。</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>排序值。</summary>
    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>备注。</summary>
    public string? Remark { get; set; }

    /// <summary>父项 ID，父项为 0。</summary>
    public int ParentId { get; set; }
}

/// <summary>
/// 更新字典项请求。
/// </summary>
public class DictionaryUpdateDto
{
    /// <summary>字典类型编码。</summary>
    public string? DictType { get; set; }

    /// <summary>字典名称。</summary>
    public string? Name { get; set; }

    /// <summary>字典值。</summary>
    public string? Value { get; set; }

    /// <summary>显示标签。</summary>
    public string? Label { get; set; }

    /// <summary>排序值。</summary>
    public int? Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool? IsEnabled { get; set; }

    /// <summary>备注。</summary>
    public string? Remark { get; set; }

    /// <summary>父项 ID。</summary>
    public int? ParentId { get; set; }
}

/// <summary>
/// 字典项信息。
/// </summary>
public class DictionaryDto
{
    /// <summary>字典 ID。</summary>
    public int Id { get; set; }

    /// <summary>字典类型编码。</summary>
    public string DictType { get; set; } = string.Empty;

    /// <summary>字典名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>字典值。</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>显示标签。</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>排序值。</summary>
    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; }

    /// <summary>备注。</summary>
    public string? Remark { get; set; }

    /// <summary>父项 ID。</summary>
    public int ParentId { get; set; }

    /// <summary>创建时间（UTC）。</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// 字典项选项。
/// </summary>
public class DictionaryItemDto
{
    /// <summary>字典值。</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>显示标签。</summary>
    public string Label { get; set; } = string.Empty;
}

/// <summary>
/// 仪表盘统计。
/// </summary>
public class DashboardStatsDto
{
    /// <summary>用户总数。</summary>
    public int UserCount { get; set; }

    /// <summary>角色总数。</summary>
    public int RoleCount { get; set; }

    /// <summary>菜单总数。</summary>
    public int MenuCount { get; set; }

    /// <summary>部门总数。</summary>
    public int DepartmentCount { get; set; }

    /// <summary>今日登录次数。</summary>
    public int TodayLoginCount { get; set; }

    /// <summary>活跃用户数。</summary>
    public int ActiveUserCount { get; set; }
}

/// <summary>
/// 仪表盘趋势。
/// </summary>
public class DashboardTrendDto
{
    /// <summary>按日期排列的趋势项。</summary>
    public List<TrendItem> Items { get; set; } = [];
}

/// <summary>
/// 趋势项。
/// </summary>
public class TrendItem
{
    /// <summary>日期（MM-dd）。</summary>
    public string Date { get; set; } = string.Empty;

    /// <summary>注册数。</summary>
    public int RegisterCount { get; set; }

    /// <summary>登录数。</summary>
    public int LoginCount { get; set; }
}

/// <summary>
/// 最近操作日志项。
/// </summary>
public class RecentLogItem
{
    /// <summary>日志 ID。</summary>
    public int Id { get; set; }

    /// <summary>操作用户名。</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>操作动作。</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>业务模块。</summary>
    public string Module { get; set; } = string.Empty;

    /// <summary>操作描述。</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>操作时间（UTC）。</summary>
    public DateTime OperatedAt { get; set; }
}
