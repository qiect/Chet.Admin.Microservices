namespace Chet.Admin.Authorization.Contracts;

/// <summary>
/// 用户访问权限投影（角色编码 + 权限码），用于 Identity 签发 JWT 与返回 user-info。
/// </summary>
public sealed record UserAccessDto(IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);

/// <summary>
/// 角色摘要信息。
/// </summary>
public sealed record RoleSummaryDto(int Id, string Code, string Name);

/// <summary>
/// 用户角色列表。
/// </summary>
public sealed record UserRolesDto(int UserId, IReadOnlyList<RoleSummaryDto> Roles);

/// <summary>
/// 用户角色分配请求。
/// </summary>
public sealed record AssignUserRolesRequest(IReadOnlyList<int> RoleIds);

/// <summary>
/// 解析后的数据权限范围。
/// </summary>
public sealed record DataScopeDto(bool IsAll, bool IncludeSelf, IReadOnlyList<int> DepartmentIds);

/// <summary>
/// 角色/菜单统计（供 Dashboard 聚合）。
/// </summary>
public sealed record AuthorizationStatsDto(int RoleCount, int MenuCount);
