namespace Chet.Admin.BuildingBlocks.Application;

/// <summary>
/// 服务间内部接口的共享约定：请求头名称与配置节名称。
/// </summary>
public static class InternalServiceDefaults
{
    /// <summary>内部调用必须携带的请求头。</summary>
    public const string HeaderName = "X-Internal-Token";

    /// <summary>共享令牌对应的配置节（Internal:SharedToken）。</summary>
    public const string SectionName = "Internal";
}
