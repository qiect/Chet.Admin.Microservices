using Asp.Versioning;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.BuildingBlocks.Web.Security;
using Chet.Admin.Notification.Application.Contracts;
using Chet.Admin.Notification.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Notification.Api.Controllers;

/// <summary>
/// 通知公告接口：发布通知、我的通知、未读数与已读管理。
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public sealed class NotificationsController : ControllerBase
{
    private readonly NotificationService _notificationService;
    private readonly ICurrentUser _currentUser;

    public NotificationsController(NotificationService notificationService, ICurrentUser currentUser)
    {
        _notificationService = notificationService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// 发布通知公告。
    /// </summary>
    /// <remarks>支持全局通知与指定接收人通知；非全局时按 recipientUserIds 建立接收人记录。</remarks>
    /// <param name="dto">发布通知请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost]
    [RequirePermission("system:notification:create")]
    public async Task<IActionResult> CreateNotification([FromBody] CreateNotificationDto dto, CancellationToken cancellationToken)
    {
        var notification = await _notificationService.CreateAsync(dto, RequireUserId(), cancellationToken);
        return Ok(ApiResponse.Ok(notification, "Notification created successfully", StatusCodes.Status201Created));
    }

    /// <summary>
    /// 分页查询全部通知。
    /// </summary>
    /// <param name="pageNumber">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="keyword">按标题或内容模糊搜索。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("paged")]
    [RequirePermission("system:notification:list")]
    public async Task<IActionResult> GetPagedNotifications(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null,
        CancellationToken cancellationToken = default)
    {
        var request = new PagedRequest { PageNumber = pageNumber, PageSize = pageSize, Keyword = keyword };
        var result = await _notificationService.GetPagedAsync(request, cancellationToken);
        return Ok(PaginatedResponse<NotificationDto>.Ok(result.Items, result.Metadata.TotalCount, result.Metadata.PageNumber, result.Metadata.PageSize, "Notifications retrieved successfully"));
    }

    /// <summary>
    /// 分页查询当前用户可见的通知。
    /// </summary>
    /// <remarks>包含全局通知与指定给当前用户的通知。</remarks>
    /// <param name="pageNumber">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="keyword">按标题或内容模糊搜索。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("my")]
    public async Task<IActionResult> GetMyNotifications(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null,
        CancellationToken cancellationToken = default)
    {
        var request = new PagedRequest { PageNumber = pageNumber, PageSize = pageSize, Keyword = keyword };
        var result = await _notificationService.GetMyAsync(RequireUserId(), request, cancellationToken);
        return Ok(PaginatedResponse<NotificationDto>.Ok(result.Items, result.Metadata.TotalCount, result.Metadata.PageNumber, result.Metadata.PageSize, "My notifications retrieved successfully"));
    }

    /// <summary>
    /// 获取当前用户未读通知数量。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _notificationService.GetUnreadCountAsync(RequireUserId(), cancellationToken), "Unread count retrieved successfully"));

    /// <summary>
    /// 标记通知为已读。
    /// </summary>
    /// <param name="id">通知 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> MarkAsRead(int id, CancellationToken cancellationToken)
    {
        await _notificationService.MarkAsReadAsync(id, RequireUserId(), cancellationToken);
        return Ok(ApiResponse.Ok(null, "Notification marked as read"));
    }

    /// <summary>
    /// 将当前用户全部通知标记为已读。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken cancellationToken)
    {
        await _notificationService.MarkAllAsReadAsync(RequireUserId(), cancellationToken);
        return Ok(ApiResponse.Ok(null, "All notifications marked as read"));
    }

    /// <summary>
    /// 删除通知。
    /// </summary>
    /// <remarks>同时删除通知的接收人记录。</remarks>
    /// <param name="id">通知 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpDelete("{id:int}")]
    [RequirePermission("system:notification:delete")]
    public async Task<IActionResult> DeleteNotification(int id, CancellationToken cancellationToken)
    {
        await _notificationService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("Notification deleted successfully"));
    }

    private int RequireUserId() => _currentUser.UserId ?? throw new UnauthorizedAccessException("未登录或登录状态已失效");
}
