# 事件驱动与消息

## 1. 事件契约（`packages/contracts`）

跨服务事件继承 `IntegrationEvent`（`EventId`、`OccurredAt`、`EventType => 类型名`），序列化使用 Web 默认（camelCase）。

| 契约项目 | 事件 / DTO | 发布方 | 消费方 |
| --- | --- | --- | --- |
| `Chet.Admin.Identity.Contracts` | `UserRegisteredIntegrationEvent { UserId, Email, Name }` | Identity（`UserService.CreateAsync` 写入 Outbox） | Notification |
| `Chet.Admin.Identity.Contracts` | 内部 DTO：`UserBasicDto`、`UserStatsDto`、`UserIdFilterRequest`、`BumpTokenVersionRequest` | — | 同步内部接口 |
| `Chet.Admin.Audit.Contracts` | `AuditLogRecordedIntegrationEvent { UserId, UserName, Action, Module, Description, TargetId, HttpMethod, RequestPath, RequestData, StatusCode, ClientIp, UserAgent, Duration, OperatedAt }` | 所有服务的 `AuditLogMiddleware`；Identity 登录/失败登录 | Audit |
| `Chet.Admin.Audit.Contracts` | `AuditDashboardSummaryDto`、`AuditTrendDto`、`AuditRecentLogDto` | — | Settings 仪表盘聚合 |
| `Chet.Admin.Authorization.Contracts` | `UserAccessDto`、`RoleSummaryDto`、`UserRolesDto`、`AssignUserRolesRequest`、`DataScopeDto`、`AuthorizationStatsDto` | — | Identity / Organization / Settings 内部调用 |
| `Chet.Admin.Organization.Contracts` | `DepartmentInternalDto`、`OrganizationStatsDto` | — | Identity / Authorization / Settings 内部调用 |

## 2. 事件信封

```json
{
  "eventId": "guid",
  "eventType": "UserRegisteredIntegrationEvent",
  "occurredAt": "2026-12-31T07:00:00+00:00",
  "producer": "identity",
  "correlationId": "trace-id",
  "payload": "{ ...camelCase JSON... }",
  "traceParent": null
}
```

`correlationId` 来自当前请求的 `ICorrelationContext`（`CorrelationIdMiddleware` 读取/生成 `X-Correlation-Id`）。

## 3. Outbox（可靠发布）

1. 用例在业务事务内调用 `IEventOutbox.EnqueueAsync(event)`，向当前服务数据库的 `outbox_messages` 插入记录。
2. 业务 `SaveChangesAsync` 与 Outbox 同事务提交（Identity 创建用户：保存用户 → 写入 Outbox → 再保存）。
3. `OutboxPublisher<TDbContext>` 按 `Messaging:Outbox:PollIntervalSeconds` 轮询未处理记录（批量 `BatchSize`），构造 `EventEnvelope` 调用 `IEventBus.PublishEnvelopeAsync`。
4. 成功写 `ProcessedAt`；失败累计 `Attempts`、记录 `LastError`（≤1000 字符），下一轮重试。

## 4. Inbox（消费幂等）

消费者在处理前调用 `IInboxGuard.IsProcessedAsync(eventId)`；处理业务数据时调用 `MarkProcessedAsync(eventId, eventType)` 并在同一 `SaveChangesAsync` 中提交业务数据与 `inbox_messages` 记录。重复投递的事件因 `EventId` 已处理而跳过。

## 5. 事件总线提供程序

### InMemory（默认，本地/测试）

- 进程内 `Dictionary<EventType, handlers>` 分发；`PublishEnvelopeAsync` 在没有订阅者时静默丢弃。
- `SubscribeAsync` 注册处理函数后阻塞直到取消（`BackgroundService` 中运行）。
- **无法跨进程**：本地多进程运行或测试进程间不会互相投递事件，适合单服务集成测试或单进程内验证。

### RabbitMQ（Compose/生产）

- 拓扑：
  - topic exchange：`chet.events`（durable）
  - 死信 exchange：`chet.events.dlx`（durable）
  - 消费队列：`chet.{serviceName}.{EventType}`（如 `chet.notification.userregisteredintegrationevent`，`serviceName` 小写）
  - 死信队列：`{消费队列}.dlq`，绑定 `chet.events.dlx` 与事件名路由键
- 队列参数：`x-dead-letter-exchange=chet.events.dlx`、`x-dead-letter-routing-key=<EventType>`。
- 发布：消息持久化、`MessageId=EventId`、`Type=EventType`、`CorrelationId`、`AppId=producer`，路由键为 `EventType`。
- 消费：手动 ack；处理成功 `BasicAck`；抛出异常记录错误并 `BasicNack(requeue:false)` 进入死信队列；关闭中取消不 ack。
- `PrefetchCount` 控制单消费者预取数量（默认 10）。

## 6. 消费宿主模式

`services/notification` 的 `UserRegisteredConsumer` 与 `services/audit` 的 `AuditLogRecordedConsumer` 均为 `BackgroundService`：

- 循环调用 `IEventBus.SubscribeAsync<TEvent>(HandleAsync, stoppingToken)`；
- 连接失败每 5 秒重试，直至成功或停止；
- 收到事件后创建 DI 作用域解析用例服务（`NotificationService` / `AuditLogService`），执行业务并提交。

## 7. 业务事件流

### 用户注册 → 欢迎通知

1. `POST /api/v1/users` 在 Identity 创建用户并写入 Outbox `UserRegisteredIntegrationEvent`。
2. （RabbitMQ）Notification 消费：Inbox 去重 → 创建 `notifications`（标题“欢迎加入”，类型 `Notification`）+ `notification_recipients`（UserId，未读）→ 写入 Inbox → 提交。
3. 用户通过 `GET /api/v1/notifications/my` 与 `GET /api/v1/notifications/unread-count` 查看。

### 写操作审计

1. 任意服务的写请求（非 GET）经 `AuditLogMiddleware` 生成 `AuditLogRecordedIntegrationEvent` 并写入本服务 Outbox。
2. 各服务通过 `OutboxPublisher` 发布到 `chet.events`。
3. Audit 消费：Inbox 去重 → 插入 `audit_logs` → 写入 Inbox → 提交。
4. 登录成功/失败由 Identity `AuthService` 直接写入 Outbox（Action 为 `Login` / `LoginFailed`，Module `Auth`），同样由 Audit 消费。
5. Audit 自身的写操作（例如清除日志）也走同一流程，由 Audit 服务消费自己的事件（同一进程内 InMemory 也可闭环，RabbitMQ 通过自身队列消费）。

## 8. 新增事件步骤

1. 在对应契约项目新增 `sealed record XxxIntegrationEvent : IntegrationEvent`。
2. 发布方在用例中注入 `IEventOutbox`，`EnqueueAsync` 后随 `SaveChangesAsync` 提交。
3. 消费方新增 `BackgroundService` 消费者（参考 `UserRegisteredConsumer`），在用例服务中注入 `IInboxGuard` 做幂等，并保存业务实体与 Inbox 记录。
4. 在消费方 Infrastructure DI 注册 `AddHostedService<XxxConsumer>()`。
5. 在消费方集成测试中通过解析用例服务直接调用 Handler（避免 InMemory 订阅时序不确定性）或使用 RabbitMQ 验证端到端。
