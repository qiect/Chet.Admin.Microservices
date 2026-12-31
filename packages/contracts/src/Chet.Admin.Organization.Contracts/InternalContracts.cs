namespace Chet.Admin.Organization.Contracts;

/// <summary>
/// 部门内部摘要，供其他服务做名称回填与数据权限部门树计算。
/// </summary>
public sealed record DepartmentInternalDto(
    int Id,
    int ParentId,
    string Name,
    string Code,
    bool IsEnabled);

/// <summary>
/// 部门统计（供 Dashboard 聚合）。
/// </summary>
public sealed record OrganizationStatsDto(int DepartmentCount);
