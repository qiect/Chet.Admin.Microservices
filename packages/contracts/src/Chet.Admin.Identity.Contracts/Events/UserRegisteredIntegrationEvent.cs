using Chet.Admin.BuildingBlocks.Application.Messaging;

namespace Chet.Admin.Identity.Contracts.Events;

/// <summary>
/// 用户注册成功集成事件（Identity 发布，Notification 等下游服务消费）。
/// </summary>
public sealed record UserRegisteredIntegrationEvent : IntegrationEvent
{
    public required int UserId { get; init; }

    public required string Email { get; init; }

    public required string Name { get; init; }
}
