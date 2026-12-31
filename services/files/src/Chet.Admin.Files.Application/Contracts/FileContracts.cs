namespace Chet.Admin.Files.Application.Contracts;

public class FileDto
{
    public int Id { get; set; }

    public string FileName { get; set; } = string.Empty;

    /// <summary>不带签名的静态路径（形如 uploads/&lt;storedName&gt;），用于持久化存储。</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>带签名与过期时间的访问 URL，供无法携带 Authorization 头的场景（如 &lt;img&gt; 标签）使用。</summary>
    public string FileUrl { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public int? UploaderId { get; set; }

    public DateTime CreatedAt { get; set; }
}
