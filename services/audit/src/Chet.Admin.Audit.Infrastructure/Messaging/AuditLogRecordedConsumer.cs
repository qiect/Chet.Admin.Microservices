using Chet.Admin.Audit.Application.Services;
using Chet.Admin.Audit.Contracts.Events;
using Chet.Admin.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Audit.Infrastructure.Messaging;

/// <summary>
/// 订阅各服务上报的审计事件并幂等落库；连接失败每 5 秒重试。
/// </summary>
public sealed class AuditLogRecordedConsumer : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEventBus _eventBus;
    private readonly ILogger<AuditLogRecordedConsumer> _logger;

    public AuditLogRecordedConsumer(IServiceScopeFactory scopeFactory, IEventBus eventBus, ILogger<AuditLogRecordedConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _eventBus = eventBus;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _eventBus.SubscribeAsync<AuditLogRecordedIntegrationEvent>(HandleAsync, stoppingToken).ConfigureAwait(false);
                break;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Subscribing to {EventType} failed; retrying in {Delay}.", nameof(AuditLogRecordedIntegrationEvent), RetryDelay);
                try
                {
                    await Task.Delay(RetryDelay, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task HandleAsync(AuditLogRecordedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var auditLogService = scope.ServiceProvider.GetRequiredService<AuditLogService>();
        await auditLogService.HandleRecordedAsync(integrationEvent, cancellationToken).ConfigureAwait(false);
    }
}
