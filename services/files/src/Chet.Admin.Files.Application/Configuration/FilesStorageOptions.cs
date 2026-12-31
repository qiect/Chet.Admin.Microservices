namespace Chet.Admin.Files.Application.Configuration;

/// <summary>
/// 文件存储配置。
/// </summary>
public sealed class FilesStorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>
    /// 上传目录（相对路径基于服务内容根目录解析，最终由 Infrastructure 解析为绝对路径）。
    /// </summary>
    public string UploadsPath { get; set; } = "data/uploads";

    /// <summary>
    /// 签名访问 URL 的有效期（分钟）。默认 7 天：页面刷新会重新获取，过期后未认证访问将返回 401。
    /// </summary>
    public int DownloadUrlTtlMinutes { get; set; } = 10080;
}
