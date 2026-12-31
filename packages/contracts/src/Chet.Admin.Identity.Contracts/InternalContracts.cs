namespace Chet.Admin.Identity.Contracts;

/// <summary>
/// 用户基础信息（供其他服务回填名称等）。
/// </summary>
public sealed record UserBasicDto(int Id, string Name, string Email, string? Avatar, int? DepartmentId);

/// <summary>
/// 用户统计（供 Dashboard 聚合）。
/// </summary>
public sealed record UserStatsDto(int UserCount);

/// <summary>
/// 按部门/用户范围查询用户 ID 的请求（供 Audit 等做数据权限过滤）。
/// </summary>
public sealed record UserIdFilterRequest(int CurrentUserId, IReadOnlyList<int> DepartmentIds, bool IncludeSelf);

/// <summary>
/// 令牌版本批量递增请求（角色/菜单变更后由 Authorization 调用 Identity）。
/// </summary>
public sealed record BumpTokenVersionRequest(IReadOnlyList<int>? UserIds, bool All);
