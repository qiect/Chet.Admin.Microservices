using Chet.Admin.BuildingBlocks.Application.Messaging;
using Chet.Admin.Identity.Contracts.Events;
using Chet.Admin.Notification.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Notification.Infrastructure.Messaging;

/// <summary>
/// 订阅用户注册事件并生成欢迎通知；连接失败每 5 秒重试。
/// </summary>
public sealed class UserRegisteredConsumer : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEventBus _eventBus;
    private readonly ILogger<UserRegisteredConsumer> _logger;

    public UserRegisteredConsumer(IServiceScopeFactory scopeFactory, IEventBus eventBus, ILogger<UserRegisteredConsumer> logger)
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
                await _eventBus.SubscribeAsync<UserRegisteredIntegrationEvent>(HandleAsync, stoppingToken).ConfigureAwait(false);
                break;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Subscribing to {EventType} failed; retrying in {Delay}.", nameof(UserRegisteredIntegrationEvent), RetryDelay);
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

    private async Task HandleAsync(UserRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var notificationService = scope.ServiceProvider.GetRequiredService<NotificationService>();
        await notificationService.HandleUserRegisteredAsync(integrationEvent, cancellationToken).ConfigureAwait(false);
    }
}
