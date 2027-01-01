namespace Chet.Admin.Notification.Application.Contracts;

/// <summary>
/// 发布通知请求。
/// </summary>
public class CreateNotificationDto
{
    /// <summary>通知标题。</summary>
    public required string Title { get; set; }

    /// <summary>通知内容。</summary>
    public required string Content { get; set; }

    /// <summary>通知类型，默认 Notification。</summary>
    public string Type { get; set; } = "Notification";

    /// <summary>优先级，默认 Normal。</summary>
    public string Priority { get; set; } = "Normal";

    /// <summary>是否全局通知。</summary>
    public bool IsGlobal { get; set; }

    /// <summary>指定接收人用户 ID 列表（非全局通知时使用）。</summary>
    public List<int>? RecipientUserIds { get; set; }
}

/// <summary>
/// 通知信息。
/// </summary>
public class NotificationDto
{
    /// <summary>通知 ID。</summary>
    public int Id { get; set; }

    /// <summary>通知标题。</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>通知内容。</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>通知类型。</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>优先级。</summary>
    public string Priority { get; set; } = string.Empty;

    /// <summary>发送人 ID。</summary>
    public int? SenderId { get; set; }

    /// <summary>发送人名称。</summary>
    public string? SenderName { get; set; }

    /// <summary>是否全局通知。</summary>
    public bool IsGlobal { get; set; }

    /// <summary>当前用户是否已读。</summary>
    public bool IsRead { get; set; }

    /// <summary>创建时间（UTC）。</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// 未读通知数量。
/// </summary>
public class UnreadCountDto
{
    /// <summary>未读通知数量。</summary>
    public int Count { get; set; }
}
