using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.Identity.Contracts.Events;
using Chet.Admin.Notification.Application.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Notification.Application.Services;

/// <summary>
/// 通知用例：公告/通知 CRUD、我的通知/未读数/已读，以及消费用户注册事件生成欢迎通知。
/// </summary>
public sealed class NotificationService
{
    private readonly INotificationDbContext _dbContext;
    private readonly IInboxGuard _inboxGuard;
    private readonly IIdentityUserClient _identityClient;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        INotificationDbContext dbContext,
        IInboxGuard inboxGuard,
        IIdentityUserClient identityClient,
        ILogger<NotificationService> logger)
    {
        _dbContext = dbContext;
        _inboxGuard = inboxGuard;
        _identityClient = identityClient;
        _logger = logger;
    }

    public async Task HandleUserRegisteredAsync(UserRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        if (await _inboxGuard.IsProcessedAsync(integrationEvent.EventId, cancellationToken).ConfigureAwait(false))
        {
            _logger.LogInformation("Skipping already processed event {EventId}.", integrationEvent.EventId);
            return;
        }

        var entity = new Domain.Notification
        {
            Title = "欢迎加入",
            Content = $"欢迎 {integrationEvent.Name}，你的账号已创建成功。",
            Type = "Notification",
            Priority = "Normal",
            IsGlobal = false,
            SenderId = null,
            CreatedAt = DateTime.UtcNow,
        };
        _dbContext.Notifications.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _dbContext.NotificationRecipients.Add(new Domain.NotificationRecipient
        {
            NotificationId = entity.Id,
            UserId = integrationEvent.UserId,
            IsRead = false,
        });
        await _inboxGuard.MarkProcessedAsync(integrationEvent.EventId, integrationEvent.EventType, cancellationToken).ConfigureAwait(false);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Welcome notification {NotificationId} created for user {UserId}.", entity.Id, integrationEvent.UserId);
    }

    public async Task<NotificationDto> CreateAsync(CreateNotificationDto dto, int? senderId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var entity = new Domain.Notification
        {
            Title = dto.Title.Trim(),
            Content = dto.Content,
            Type = string.IsNullOrWhiteSpace(dto.Type) ? "Notification" : dto.Type,
            Priority = string.IsNullOrWhiteSpace(dto.Priority) ? "Normal" : dto.Priority,
            IsGlobal = dto.IsGlobal,
            SenderId = senderId,
            CreatedAt = DateTime.UtcNow,
        };
        _dbContext.Notifications.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (!dto.IsGlobal && dto.RecipientUserIds is { Count: > 0 })
        {
            foreach (var userId in dto.RecipientUserIds.Distinct())
            {
                _dbContext.NotificationRecipients.Add(new Domain.NotificationRecipient
                {
                    NotificationId = entity.Id,
                    UserId = userId,
                    IsRead = false,
                });
            }

            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return ToDto(entity);
    }

    public async Task<PagedResult<NotificationDto>> GetPagedAsync(PagedRequest request, CancellationToken cancellationToken = default)
    {
        request.Normalize();
        var query = _dbContext.Notifications.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(n => n.Title.Contains(keyword) || n.Content.Contains(keyword));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.OrderByDescending(n => n.CreatedAt).Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken).ConfigureAwait(false);
        var dtos = items.Select(ToDto).ToList();

        var senderIds = dtos.Where(d => d.SenderId.HasValue).Select(d => d.SenderId!.Value).Distinct().ToList();
        foreach (var senderId in senderIds)
        {
            var name = await TryGetSenderNameAsync(senderId, cancellationToken).ConfigureAwait(false);
            foreach (var dto in dtos.Where(d => d.SenderId == senderId))
            {
                dto.SenderName = name;
            }
        }

        return new PagedResult<NotificationDto>(dtos, request.PageNumber, request.PageSize, total);
    }

    public async Task<PagedResult<NotificationDto>> GetMyAsync(int userId, PagedRequest request, CancellationToken cancellationToken = default)
    {
        request.Normalize();
        var query = _dbContext.Notifications.AsNoTracking()
            .Where(n => n.IsGlobal || _dbContext.NotificationRecipients.Any(r => r.NotificationId == n.Id && r.UserId == userId));
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(n => n.Title.Contains(keyword) || n.Content.Contains(keyword));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.OrderByDescending(n => n.CreatedAt).Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken).ConfigureAwait(false);
        var ids = items.Select(n => n.Id).ToList();
        var recipients = await _dbContext.NotificationRecipients.AsNoTracking()
            .Where(r => r.UserId == userId && ids.Contains(r.NotificationId))
            .ToDictionaryAsync(r => r.NotificationId, cancellationToken)
            .ConfigureAwait(false);

        var dtos = items.Select(n =>
        {
            var dto = ToDto(n);
            recipients.TryGetValue(n.Id, out var recipient);
            dto.IsRead = n.IsGlobal ? recipient?.IsRead ?? false : recipient?.IsRead ?? true;
            return dto;
        }).ToList();

        return new PagedResult<NotificationDto>(dtos, request.PageNumber, request.PageSize, total);
    }

    public async Task<UnreadCountDto> GetUnreadCountAsync(int userId, CancellationToken cancellationToken = default)
    {
        var globalUnread = await _dbContext.Notifications.AsNoTracking()
            .CountAsync(n => n.IsGlobal && !_dbContext.NotificationRecipients.Any(r => r.NotificationId == n.Id && r.UserId == userId && r.IsRead), cancellationToken)
            .ConfigureAwait(false);
        var personalUnread = await _dbContext.NotificationRecipients.AsNoTracking()
            .CountAsync(r => r.UserId == userId && !r.IsRead && !_dbContext.Notifications.Any(n => n.Id == r.NotificationId && n.IsGlobal), cancellationToken)
            .ConfigureAwait(false);
        return new UnreadCountDto { Count = globalUnread + personalUnread };
    }

    public async Task MarkAsReadAsync(int notificationId, int userId, CancellationToken cancellationToken = default)
    {
        _ = await _dbContext.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Domain.Notification), notificationId);
        var recipient = await _dbContext.NotificationRecipients
            .FirstOrDefaultAsync(r => r.NotificationId == notificationId && r.UserId == userId, cancellationToken)
            .ConfigureAwait(false);
        if (recipient is null)
        {
            _dbContext.NotificationRecipients.Add(new Domain.NotificationRecipient
            {
                NotificationId = notificationId,
                UserId = userId,
                IsRead = true,
                ReadAt = DateTime.UtcNow,
            });
        }
        else if (!recipient.IsRead)
        {
            recipient.IsRead = true;
            recipient.ReadAt = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task MarkAllAsReadAsync(int userId, CancellationToken cancellationToken = default)
    {
        var unread = await _dbContext.NotificationRecipients
            .Where(r => r.UserId == userId && !r.IsRead)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (var recipient in unread)
        {
            recipient.IsRead = true;
            recipient.ReadAt = DateTime.UtcNow;
        }

        var globalIds = await _dbContext.Notifications.AsNoTracking()
            .Where(n => n.IsGlobal).Select(n => n.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        var existing = await _dbContext.NotificationRecipients.AsNoTracking()
            .Where(r => r.UserId == userId).Select(r => r.NotificationId).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var notificationId in globalIds.Except(existing))
        {
            _dbContext.NotificationRecipients.Add(new Domain.NotificationRecipient
            {
                NotificationId = notificationId,
                UserId = userId,
                IsRead = true,
                ReadAt = DateTime.UtcNow,
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Notifications.FirstOrDefaultAsync(n => n.Id == id, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Domain.Notification), id);
        _dbContext.NotificationRecipients.RemoveRange(await _dbContext.NotificationRecipients.Where(r => r.NotificationId == id).ToListAsync(cancellationToken).ConfigureAwait(false));
        _dbContext.Notifications.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<string?> TryGetSenderNameAsync(int senderId, CancellationToken cancellationToken)
    {
        try
        {
            return await _identityClient.GetUserNameAsync(senderId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to resolve sender name for user {UserId}.", senderId);
            return null;
        }
    }

    private static NotificationDto ToDto(Domain.Notification entity) => new()
    {
        Id = entity.Id,
        Title = entity.Title,
        Content = entity.Content,
        Type = entity.Type,
        Priority = entity.Priority,
        SenderId = entity.SenderId,
        IsGlobal = entity.IsGlobal,
        CreatedAt = entity.CreatedAt,
    };
}
