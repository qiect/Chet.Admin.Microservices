using Chet.Admin.BuildingBlocks;

namespace Chet.Admin.Files.Domain;

/// <summary>
/// 文件元数据实体：物理文件以 GUID 重命名存放在上传目录，数据库仅保存元数据。
/// </summary>
public sealed class FileEntity : Entity<int>
{
    public string FileName { get; set; } = string.Empty;

    public string StoredName { get; set; } = string.Empty;

    public string FilePath { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public string? Description { get; set; }

    public int? UploaderId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public void AssignId(int id) => Id = id;
}
