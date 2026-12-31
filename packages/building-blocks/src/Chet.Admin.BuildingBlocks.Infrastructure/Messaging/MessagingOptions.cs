using Microsoft.Extensions.Options;

namespace Chet.Admin.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// 消息传输配置。
/// </summary>
public sealed class MessagingOptions
{
    public const string SectionName = "Messaging";

    /// <summary>
    /// 当前服务名，用于信封 producer 和消费队列命名。
    /// </summary>
    public string ServiceName { get; set; } = string.Empty;

    /// <summary>
    /// 事件总线实现：InMemory 或 RabbitMq。
    /// </summary>
    public string Provider { get; set; } = "InMemory";

    public OutboxOptions Outbox { get; set; } = new();

    public RabbitMqOptions RabbitMq { get; set; } = new();
}

public sealed class OutboxOptions
{
    public int PollIntervalSeconds { get; set; } = 5;

    public int BatchSize { get; set; } = 50;
}

public sealed class RabbitMqOptions
{
    public string HostName { get; set; } = "localhost";

    public int Port { get; set; } = 5672;

    public string UserName { get; set; } = "guest";

    public string Password { get; set; } = "guest";

    public string VirtualHost { get; set; } = "/";

    public string Exchange { get; set; } = "chet.events";

    public string DeadLetterExchange { get; set; } = "chet.events.dlx";

    public int PrefetchCount { get; set; } = 10;
}

internal static class EventSerializer
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new(System.Text.Json.JsonSerializerDefaults.Web);
}

internal sealed class NullCorrelationContext : Chet.Admin.BuildingBlocks.Application.Abstractions.ICorrelationContext
{
    public string? CorrelationId => null;
}
