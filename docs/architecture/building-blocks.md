# 共享构建块（Building Blocks）

`packages/building-blocks/src` 包含四个共享项目，所有服务通过项目引用复用，只承载技术能力与契约，不包含业务规则。

| 项目 | 职责 |
| --- | --- |
| `Chet.Admin.BuildingBlocks` | `Entity<TId>`、`AggregateRoot<TId>`、`IDomainEvent`、`DomainEvent` |
| `Chet.Admin.BuildingBlocks.Application` | 用例抽象、集成事件/事件总线、分页、异常、JWT 配置 |
| `Chet.Admin.BuildingBlocks.Infrastructure` | 共享 `ChetDbContext`（Outbox/Inbox）、事件总线实现、Outbox/Inbox 组件、迁移辅助 |
| `Chet.Admin.BuildingBlocks.Web` | 统一主机配置、统一响应、认证授权、校验、改密与审计中间件 |

## 1. Application

### 端口抽象（`Abstractions`）

| 接口 | 说明 |
| --- | --- |
| `IUnitOfWork` | `SaveChangesAsync`，业务写入与 Outbox 写入同一事务提交 |
| `IEventOutbox` | `EnqueueAsync<TEvent>` 写入 Outbox（仍需 `SaveChangesAsync` 提交） |
| `IInboxGuard` | `IsProcessedAsync(eventId)` / `MarkProcessedAsync(eventId, eventType)`，消费幂等 |
| `ICorrelationContext` | 当前链路 `CorrelationId` |
| `ICurrentUser` | `IsAuthenticated`、`int? UserId`、`Name`、`Email` |

### 分页（`Common/Pagination.cs`）

- `PagedRequest`：`PageNumber`（默认 1）、`PageSize`（默认 20，上限 100）、`Keyword`、`DictType`、`Skip`、`Normalize(maxPageSize = 100)`。
- `PagedResult<T>`：`Items` + `Metadata`（`PageNumber`、`PageSize`、`TotalCount`、`TotalPages`、`HasPreviousPage`、`HasNextPage`），JSON 输出为 `{ "items": [...], "metadata": { "totalCount": ... } }`，与前端分页契约一致。

### 异常（`Exceptions.cs`）

`AppException` 派生：`NotFoundException`(404)、`BadRequestException`(400)、`ConflictException`(409)、`UnauthorizedException`(401)、`ForbiddenException`(403)、`BusinessRuleException`(400)。由 Web 异常中间件统一转换为 `ApiResponse.Error(message, statusCode)`。

### 安全配置

`JwtOptions`（`Jwt` 节点）：`Issuer`、`Audience`、`SecretKey`、`AccessTokenMinutes`（30）、`RefreshTokenDays`（7），`DevelopmentSecret` 为开发占位密钥（Production 拒绝使用）。

### 事件抽象（`Messaging.cs`）

`IIntegrationEvent` / `IntegrationEvent`（`EventId`、`OccurredAt`、`EventType`）、`EventEnvelope`、`IEventBus`（`PublishAsync`、`PublishEnvelopeAsync`、`SubscribeAsync`）。

## 2. Infrastructure

### `ChetDbContext`

- 统一暴露 `DbSet<OutboxMessage> OutboxMessages`（表 `outbox_messages`）与 `DbSet<InboxMessage> InboxMessages`（表 `inbox_messages`），并建立索引。
- 子类重写 `OnModelCreatingCore(ModelBuilder)` 映射业务实体。
- 将 `DateTimeOffset` / `DateTimeOffset?` 统一转换为 UTC ticks（`long` / `long?`），解决 SQLite 无法排序/比较 `DateTimeOffset` 的问题。

### 消息与 Outbox/Inbox

- `OutboxWriter<TDbContext>`：将事件序列化为 Outbox 记录，`Id = EventId`，带 `CorrelationId` 与 `OccurredAt`。
- `OutboxPublisher<TDbContext>`：后台按 `Messaging:Outbox:PollIntervalSeconds` 轮询未处理记录，批量投递到 `IEventBus`；成功后写 `ProcessedAt`，失败记录 `LastError` 与 `Attempts` 下次重试。
- `InboxGuard<TDbContext>`：按 `EventId` 判断是否已处理；`MarkProcessedAsync` 写入 `inbox_messages`。
- `InMemoryEventBus`：进程内字典分发，无订阅者时消息直接丢弃，仅适合单进程/测试；`SubscribeAsync` 阻塞直到取消。
- `RabbitMqEventBus`：发布到 topic exchange；订阅时声明队列、死信交换机与 `.dlq` 队列并手动 ack；异常消息 nack 不重入队列进入死信，连接失败由消费者重试。
- `AddChetMessaging<TDbContext>(configuration)`：绑定并校验 `MessagingOptions`，注册 Outbox/Inbox、两种事件总线实现（运行时按 `Provider` 解析）与 `OutboxPublisher<TDbContext>` 后台任务。
- `AddChetDbContextMapping<TDbContext>()`：将具体 DbContext 映射为 `ChetDbContext`，供审计中间件写入 Outbox。

### 迁移辅助

`ApplyMigrationsAsync<TDbContext>()`：自动创建 SQLite 数据库文件目录并执行 `Database.MigrateAsync()`。

## 3. Web

### 主机配置

- `AddChetServiceDefaults<TDbContext>(serviceName)`：Serilog 结构化日志（属性 `Service`、`Environment`）+ 带 `database` 标签的健康检查；`/health/live` 仅进程存活，`/health/ready` 检查数据库连通性。
- `AddChetApi(configuration, configure)`：注册 `ICurrentUser`/`ICorrelationContext`、权限策略提供器与处理器、Controllers（含 `ValidationFilter`、枚举转字符串）、API 版本（URL 段 / `X-API-Version` / `api-version` 查询）、Swagger（Bearer）、JWT Bearer 认证（`MapInboundClaims=false`、`NameClaimType=ClaimTypes.Name`、`RoleClaimType=ClaimTypes.Role`，`OnChallenge` 输出 `ApiResponse` 401）。`Jwt` 配置校验：密钥 ≥32 字符、Production 禁止 `DevelopmentSecret`、有效期为正。
- `UseChetApi()` 管道顺序：`CorrelationIdMiddleware` → `ExceptionHandlingMiddleware` →（Development）Swagger → `UseAuthentication` → `UseAuthorization` → `PasswordChangeRequiredMiddleware` → `AuditLogMiddleware`。
- `MapChetEndpoints()`：映射 `/health/live`、`/health/ready`，响应 `{ status, checks }`。

### 内部接口防护（`InternalServiceAuthMiddleware`）

- 所有 `/internal/*` 请求必须携带与 `Internal:SharedToken` 一致的 `X-Internal-Token` 请求头（常量时间比较），否则返回 403 + `ApiResponse.Error`。
- `Internal:SharedToken` 为空时：Development 放行（本地联调）；Production 拒绝全部 `/internal/*` 请求（fail-closed）。
- 各服务内部 HTTP 客户端通过 `HttpClientExtensions` 自动附加 `X-Internal-Token`。

### 统一响应（`Responses/ApiResponse.cs`）

- `ApiResponse` / `ApiResponse<T>`：`{ statusCode, success, message, timestamp, data }`。
- `PaginatedResponse<T> : ApiResponse<PagedResult<T>>`：`data = { items, metadata }`。
- `ValidationErrorResponse : ApiResponseBase`：`success=false`、`message="Validation failed"`、`errors: { field: [...] }`（HTTP 400）。
- `ExceptionHandlingMiddleware`：FluentValidation `ValidationException` → 400 `ValidationErrorResponse`；`AppException` → 其 `StatusCode` 的 `ApiResponse.Error`；`UnauthorizedAccessException` → 401；其他 → 500（对外不泄露堆栈，内部记 Error 日志）。
- JWT 认证失败/缺失返回 HTTP 401 + `ApiResponse.Error`（过期提示“登录已过期，请重新登录”，否则“未授权访问，请先登录”）。

### 权限（`Security/PermissionAuthorization.cs`）

- `[RequirePermission("code")]`：动态策略 `Permission:{code}`。
- `PermissionAuthorizationHandler`：已认证且满足 `admin` 角色 **或** JWT 含匹配 `permission` 声明即通过；无权限返回 403。
- `PermissionPolicyProvider`：按策略名前缀动态构造 `PermissionRequirement`。

### 强制改密（`PasswordChangeRequiredMiddleware`）

- 命中条件：`HttpContext.Items["MustChangePassword"] == true`（Identity 校验阶段按数据库写入）或 JWT 声明 `must_change_password=true`（其他服务依据令牌声明）。
- 仅放行路径后缀：`/auth/change-password`、`/auth/force-change-password`、`/auth/logout`、`/auth/user-info`、`/auth/profile`、`/auth/captcha`；其余返回 HTTP 403 + `ApiResponse.Error("密码已过期或需要修改，请先修改密码", 403)`。

### 审计中间件（`AuditLogMiddleware`）

- 仅处理已认证用户发往 `/api/v*` 的写操作（非 GET/HEAD/OPTIONS）。
- 请求体（非表单、≤100KB）按键名脱敏：包含 `password`、`token`、`secret`、`captcha`、`apikey`、`api_key`、`authorization`（忽略大小写）的值替换为 `***`，非 JSON 省略，超过 2000 字符截断。
- 根据路径段与 HTTP 方法映射 `Module`（User/Role/Menu/Department/Dictionary/Auth/AuditLog/File/Notification/Dashboard/OnlineUser）与 `Action`（Create/Update/Delete，Auth 登录相关识别 Login/Logout），生成中文描述 `"{模块} - {动作}"`。
- 通过 `IEventOutbox` 写入 `AuditLogRecordedIntegrationEvent` 并 `SaveChangesAsync`；Outbox 属于当前服务数据库，随后由 `OutboxPublisher` 发布到事件总线。失败仅记日志，不影响主请求。

## 4. 新服务接入约定

1. 引用 `BuildingBlocks.Web`（Api 层）与 `BuildingBlocks.Infrastructure`（Infrastructure 层）。
2. `Program.cs` 调用 `AddChetServiceDefaults<TDbContext>`、应用/基础设施注册、`AddChetApi`；启动时 `ApplyMigrationsAsync`（和/或种子数据）。
3. `DbContext` 继承 `ChetDbContext` 并重写 `OnModelCreatingCore`；服务内注册 `AddChetDbContextMapping` 与 `AddChetMessaging`（如需 Outbox/Inbox/事件）。
4. 控制器返回 `ApiResponse` / `PaginatedResponse<T>`；写接口标注 `[RequirePermission]`；内部接口使用独立控制器、`[Route("internal/...")]`、`[AllowAnonymous]` 且不配置网关路由。
