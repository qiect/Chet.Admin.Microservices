namespace Chet.Admin.BuildingBlocks.Application.Messaging;

/// <summary>
/// 跨服务集成事件标记接口。
/// </summary>
public interface IIntegrationEvent
{
    Guid EventId { get; }

    DateTimeOffset OccurredAt { get; }

    string EventType { get; }
}

/// <summary>
/// 集成事件默认基类：提供 EventId、发生时间和事件类型。
/// </summary>
public abstract record IntegrationEvent : IIntegrationEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();

    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;

    public string EventType => GetType().Name;
}

/// <summary>
/// 消息传输信封，包含追踪和路由所需的元数据。
/// </summary>
public sealed record EventEnvelope(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredAt,
    string Producer,
    string? CorrelationId,
    string Payload,
    string? TraceParent = null);

/// <summary>
/// 事件总线抽象：默认提供 InMemory 实现用于本地/测试，生产可切换 RabbitMQ。
/// </summary>
public interface IEventBus
{
    Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent;

    /// <summary>
    /// 直接发布已序列化的信封，供 outbox 投递器使用。
    /// </summary>
    Task PublishEnvelopeAsync(EventEnvelope envelope, CancellationToken cancellationToken = default);

    /// <summary>
    /// 注册订阅并持续消费，直到 <paramref name="cancellationToken"/> 取消。
    /// </summary>
    Task SubscribeAsync<TEvent>(Func<TEvent, CancellationToken, Task> handler, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent;
}
