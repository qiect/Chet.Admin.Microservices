using System.Text;
using System.Text.Json;
using Chet.Admin.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Chet.Admin.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// RabbitMQ 事件总线：topic exchange 按事件类型路由，队列带死信交换机和死信队列。
/// </summary>
public sealed class RabbitMqEventBus : IEventBus, IDisposable
{
    private readonly MessagingOptions _options;
    private readonly ILogger<RabbitMqEventBus> _logger;
    private readonly object _gate = new();
    private IConnection? _connection;
    private IModel? _publishChannel;
    private bool _disposed;

    public RabbitMqEventBus(IOptions<MessagingOptions> options, ILogger<RabbitMqEventBus> logger)
    {
        _options = options.Value;
        _logger = logger;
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

    public Task PublishEnvelopeAsync(EventEnvelope envelope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        cancellationToken.ThrowIfCancellationRequested();

        var channel = EnsurePublishChannel();
        var properties = channel.CreateBasicProperties();
        properties.Persistent = true;
        properties.ContentType = "application/json";
        properties.MessageId = envelope.EventId.ToString();
        properties.Type = envelope.EventType;
        properties.CorrelationId = envelope.CorrelationId;
        properties.AppId = string.IsNullOrWhiteSpace(envelope.Producer) ? _options.ServiceName : envelope.Producer;

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(envelope, EventSerializer.Options));
        channel.BasicPublish(_options.RabbitMq.Exchange, routingKey: envelope.EventType, basicProperties: properties, body: body);
        // 启用 publisher confirm：等待 broker 落盘确认，避免网络瞬断时消息标记成功但实际丢失。
        channel.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5));
        return Task.CompletedTask;
    }

    public async Task SubscribeAsync<TEvent>(Func<TEvent, CancellationToken, Task> handler, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(handler);
        var eventName = typeof(TEvent).Name;
        var queue = $"chet.{_options.ServiceName.ToLowerInvariant()}.{eventName}";
        var deadLetterQueue = $"{queue}.dlq";

        IConnection? connection = null;
        IModel? channel = null;
        try
        {
            connection = CreateFactory().CreateConnection();
            channel = connection.CreateModel();

            channel.ExchangeDeclare(_options.RabbitMq.Exchange, ExchangeType.Topic, durable: true, autoDelete: false, arguments: null);
            channel.ExchangeDeclare(_options.RabbitMq.DeadLetterExchange, ExchangeType.Topic, durable: true, autoDelete: false, arguments: null);
            channel.QueueDeclare(queue, durable: true, exclusive: false, autoDelete: false, arguments: new Dictionary<string, object>
            {
                ["x-dead-letter-exchange"] = _options.RabbitMq.DeadLetterExchange,
                ["x-dead-letter-routing-key"] = eventName,
            });
            channel.QueueDeclare(deadLetterQueue, durable: true, exclusive: false, autoDelete: false, arguments: null);
            channel.QueueBind(deadLetterQueue, _options.RabbitMq.DeadLetterExchange, eventName);
            channel.QueueBind(queue, _options.RabbitMq.Exchange, eventName);
            channel.BasicQos(0, (ushort)Math.Max(1, _options.RabbitMq.PrefetchCount), false);

            var consumer = new AsyncEventingBasicConsumer(channel);
            consumer.Received += async (_, args) =>
            {
                try
                {
                    var envelope = JsonSerializer.Deserialize<EventEnvelope>(args.Body.Span, EventSerializer.Options)
                        ?? throw new InvalidOperationException("Invalid event envelope.");
                    var integrationEvent = JsonSerializer.Deserialize<TEvent>(envelope.Payload, EventSerializer.Options)
                        ?? throw new InvalidOperationException($"Unable to deserialize integration event '{eventName}'.");

                    await handler(integrationEvent, cancellationToken).ConfigureAwait(false);
                    if (channel.IsOpen)
                    {
                        channel.BasicAck(args.DeliveryTag, multiple: false);
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    // 主机关闭中：不 ack，消息回到队列
                }
                catch (Exception ex)
                {
                    // 瞬时失败先重试一次（requeue 后 redelivered=true），再次失败才进入死信队列，避免 DB 抖动直接丢消息。
                    if (!args.Redelivered && channel.IsOpen)
                    {
                        _logger.LogWarning(ex, "Consuming {EventType} failed; requeueing once for retry.", eventName);
                        await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None).ConfigureAwait(false);
                        if (channel.IsOpen)
                        {
                            channel.BasicNack(args.DeliveryTag, multiple: false, requeue: true);
                            return;
                        }
                    }

                    _logger.LogError(ex, "Consuming {EventType} failed after retry; message moved to dead-letter queue.", eventName);
                    if (channel.IsOpen)
                    {
                        channel.BasicNack(args.DeliveryTag, multiple: false, requeue: false);
                    }
                }
            };

            channel.BasicConsume(queue, autoAck: false, consumer: consumer);

            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // 正常取消
            }
        }
        finally
        {
            channel?.Dispose();
            connection?.Dispose();
        }
    }

    private IModel EnsurePublishChannel()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_connection is null || !_connection.IsOpen)
            {
                _connection?.Dispose();
                _connection = CreateFactory().CreateConnection();
                _publishChannel?.Dispose();
                _publishChannel = null;
            }

            if (_publishChannel is null || !_publishChannel.IsOpen)
            {
                _publishChannel?.Dispose();
                _publishChannel = _connection.CreateModel();
                _publishChannel.ExchangeDeclare(_options.RabbitMq.Exchange, ExchangeType.Topic, durable: true, autoDelete: false, arguments: null);
                _publishChannel.ExchangeDeclare(_options.RabbitMq.DeadLetterExchange, ExchangeType.Topic, durable: true, autoDelete: false, arguments: null);
                _publishChannel.ConfirmSelect();
            }

            return _publishChannel;
        }
    }

    private ConnectionFactory CreateFactory() => new()
    {
        HostName = _options.RabbitMq.HostName,
        Port = _options.RabbitMq.Port,
        UserName = _options.RabbitMq.UserName,
        Password = _options.RabbitMq.Password,
        VirtualHost = _options.RabbitMq.VirtualHost,
        DispatchConsumersAsync = true,
        AutomaticRecoveryEnabled = true,
    };

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _publishChannel?.Dispose();
            _connection?.Dispose();
        }
    }
}
