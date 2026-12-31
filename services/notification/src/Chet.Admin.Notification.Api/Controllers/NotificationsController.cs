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

    [HttpPost]
    [RequirePermission("system:notification:create")]
    public async Task<IActionResult> CreateNotification([FromBody] CreateNotificationDto dto, CancellationToken cancellationToken)
    {
        var notification = await _notificationService.CreateAsync(dto, RequireUserId(), cancellationToken);
        return Ok(ApiResponse.Ok(notification, "Notification created successfully", StatusCodes.Status201Created));
    }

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

    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _notificationService.GetUnreadCountAsync(RequireUserId(), cancellationToken), "Unread count retrieved successfully"));

    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> MarkAsRead(int id, CancellationToken cancellationToken)
    {
        await _notificationService.MarkAsReadAsync(id, RequireUserId(), cancellationToken);
        return Ok(ApiResponse.Ok(null, "Notification marked as read"));
    }

    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken cancellationToken)
    {
        await _notificationService.MarkAllAsReadAsync(RequireUserId(), cancellationToken);
        return Ok(ApiResponse.Ok(null, "All notifications marked as read"));
    }

    [HttpDelete("{id:int}")]
    [RequirePermission("system:notification:delete")]
    public async Task<IActionResult> DeleteNotification(int id, CancellationToken cancellationToken)
    {
        await _notificationService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("Notification deleted successfully"));
    }

    private int RequireUserId() => _currentUser.UserId ?? throw new UnauthorizedAccessException("未登录或登录状态已失效");
}
