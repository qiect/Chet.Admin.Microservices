namespace Chet.Admin.Files.Application.Contracts;

/// <summary>
/// 文件信息。
/// </summary>
public class FileDto
{
    /// <summary>文件 ID。</summary>
    public int Id { get; set; }

    /// <summary>原始文件名。</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>不带签名的静态路径（形如 uploads/&lt;storedName&gt;），用于持久化存储。</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>带签名与过期时间的访问 URL，供无法携带 Authorization 头的场景（如 &lt;img&gt; 标签）使用。</summary>
    public string FileUrl { get; set; } = string.Empty;

    /// <summary>MIME 类型。</summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>文件大小（字节）。</summary>
    public long FileSize { get; set; }

    /// <summary>上传人 ID。</summary>
    public int? UploaderId { get; set; }

    /// <summary>上传时间（UTC）。</summary>
    public DateTime CreatedAt { get; set; }
}
