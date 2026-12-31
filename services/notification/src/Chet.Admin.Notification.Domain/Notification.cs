using Chet.Admin.BuildingBlocks;

namespace Chet.Admin.Notification.Domain;

/// <summary>
/// 通知公告实体。
/// </summary>
public sealed class Notification : Entity<int>
{
    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public string Type { get; set; } = "Notification";

    public string Priority { get; set; } = "Normal";

    public int? SenderId { get; set; }

    public bool IsGlobal { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// 通知接收人及已读状态。
/// </summary>
public sealed class NotificationRecipient
{
    public int Id { get; set; }

    public int NotificationId { get; set; }

    public int UserId { get; set; }

    public bool IsRead { get; set; }

    public DateTime? ReadAt { get; set; }
}
