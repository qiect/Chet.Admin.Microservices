using System.Text.Json;
using Chet.Admin.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.Options;

namespace Chet.Admin.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// 进程内事件总线：用于本地开发、单元测试或单服务内验证 outbox/inbox 流程。
/// 注意：InMemory 无法跨进程投递，多服务联调请使用 RabbitMq。
/// </summary>
public sealed class InMemoryEventBus : IEventBus
{
    private readonly object _gate = new();
    private readonly Dictionary<string, List<Func<EventEnvelope, CancellationToken, Task>>> _handlers = new(StringComparer.Ordinal);
    private readonly MessagingOptions _options;

    public InMemoryEventBus(IOptions<MessagingOptions> options)
    {
        _options = options.Value;
    }

    public Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var envelope = new EventEnvelope(
            integrationEvent.EventId,
            integrationEvent.EventType,
            integrationEvent.OccurredAt,
            _options.ServiceName,
            null,
            JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType(), EventSerializer.Options));
        return PublishEnvelopeAsync(envelope, cancellationToken);
    }

    public async Task PublishEnvelopeAsync(EventEnvelope envelope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        List<Func<EventEnvelope, CancellationToken, Task>> handlers;
        lock (_gate)
        {
            if (!_handlers.TryGetValue(envelope.EventType, out var list) || list.Count == 0)
            {
                return;
            }

            handlers = [.. list];
        }

        foreach (var handler in handlers)
        {
            await handler(envelope, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task SubscribeAsync<TEvent>(Func<TEvent, CancellationToken, Task> handler, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(handler);
        var eventName = typeof(TEvent).Name;

        async Task Wrapped(EventEnvelope envelope, CancellationToken token)
        {
            var integrationEvent = JsonSerializer.Deserialize<TEvent>(envelope.Payload, EventSerializer.Options)
                ?? throw new InvalidOperationException($"Unable to deserialize integration event '{eventName}'.");
            await handler(integrationEvent, token).ConfigureAwait(false);
        }

        lock (_gate)
        {
            if (!_handlers.TryGetValue(eventName, out var list))
            {
                list = [];
                _handlers[eventName] = list;
            }

            list.Add(Wrapped);
        }

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 正常取消
        }
        finally
        {
            lock (_gate)
            {
                if (_handlers.TryGetValue(eventName, out var list))
                {
                    list.Remove(Wrapped);
                }
            }
        }
    }
}
