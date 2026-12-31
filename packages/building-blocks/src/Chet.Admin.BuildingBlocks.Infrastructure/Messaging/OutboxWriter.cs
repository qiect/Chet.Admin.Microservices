using System.Text.Json;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.BuildingBlocks.Application.Messaging;
using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;

namespace Chet.Admin.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// 将集成事件写入当前服务 DbContext 的 outbox 表，等待随业务事务一起提交。
/// </summary>
public sealed class OutboxWriter<TDbContext> : IEventOutbox
    where TDbContext : ChetDbContext
{
    private readonly TDbContext _dbContext;
    private readonly ICorrelationContext _correlationContext;

    public OutboxWriter(TDbContext dbContext, ICorrelationContext correlationContext)
    {
        _dbContext = dbContext;
        _correlationContext = correlationContext;
    }

    public Task EnqueueAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        cancellationToken.ThrowIfCancellationRequested();

        _dbContext.OutboxMessages.Add(new OutboxMessage
        {
            Id = integrationEvent.EventId,
            EventType = integrationEvent.EventType,
            Payload = JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType(), EventSerializer.Options),
            CorrelationId = _correlationContext.CorrelationId,
            OccurredAt = integrationEvent.OccurredAt,
        });
        return Task.CompletedTask;
    }
}

/// <summary>
/// 消费端幂等守卫：基于 inbox 表判断事件是否已处理。
/// </summary>
public sealed class InboxGuard<TDbContext> : IInboxGuard
    where TDbContext : ChetDbContext
{
    private readonly TDbContext _dbContext;

    public InboxGuard(TDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<bool> IsProcessedAsync(Guid eventId, CancellationToken cancellationToken = default)
    {
        return Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(
            _dbContext.InboxMessages.Where(x => x.EventId == eventId && x.ProcessedAt != null),
            cancellationToken);
    }

    public Task MarkProcessedAsync(Guid eventId, string eventType, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = DateTimeOffset.UtcNow;
        if (!_dbContext.InboxMessages.Local.Any(x => x.EventId == eventId))
        {
            _dbContext.InboxMessages.Add(new InboxMessage
            {
                EventId = eventId,
                EventType = eventType,
                ReceivedAt = now,
                ProcessedAt = now,
            });
        }

        return Task.CompletedTask;
    }
}
