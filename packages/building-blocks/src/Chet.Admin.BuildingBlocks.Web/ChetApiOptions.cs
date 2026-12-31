namespace Chet.Admin.BuildingBlocks.Web;

/// <summary>
/// 单个服务的 API 元信息。
/// </summary>
public sealed class ChetApiOptions
{
    public string ServiceName { get; set; } = "service";

    public string Title { get; set; } = "Chet.Admin Service";

    public string Description { get; set; } = "Chet.Admin microservice template API";

    public bool EnableSwagger { get; set; } = true;
}
