using Chet.Admin.BuildingBlocks.Application.Messaging;

namespace Chet.Admin.BuildingBlocks.Application.Abstractions;

/// <summary>
/// 工作单元：由各服务 DbContext 实现，保证业务写入与 outbox 写入在同一事务中提交。
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// 事件 outbox 写入端口。调用后仍需通过工作单元提交事务。
/// </summary>
public interface IEventOutbox
{
    Task EnqueueAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent;
}

/// <summary>
/// 消费者幂等守卫（inbox）。
/// </summary>
public interface IInboxGuard
{
    Task<bool> IsProcessedAsync(Guid eventId, CancellationToken cancellationToken = default);

    Task MarkProcessedAsync(Guid eventId, string eventType, CancellationToken cancellationToken = default);
}

/// <summary>
/// 当前请求链路上下文，用于消息信封透传 correlationId。
/// </summary>
public interface ICorrelationContext
{
    string? CorrelationId { get; }
}

/// <summary>
/// 当前请求用户上下文（由网关透传的 JWT 解析）。
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    int? UserId { get; }

    string? Name { get; }

    string? Email { get; }
}
