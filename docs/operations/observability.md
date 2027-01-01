# 可观测性与排错

## 1. 日志

- 所有服务使用 Serilog 控制台输出：`[HH:mm:ss 级别] [Service] 消息`，属性包含 `Service`（gateway/identity/...）与 `Environment`；`Microsoft.AspNetCore` 与 `Microsoft.EntityFrameworkCore` 降为 Warning。
- 请求链路通过 `X-Correlation-Id` 关联：网关生成/透传并写回响应头；服务 `CorrelationIdMiddleware` 写入日志上下文与 Outbox 记录（`correlation_id` 列）；RabbitMQ 信封 `CorrelationId` 继续传递。
- 异常：`ExceptionHandlingMiddleware` 对业务异常记 Warning，对未处理异常记 Error（含请求方法/路径与堆栈），客户端只收到脱敏的 `ApiResponse.Error`。
- 审计中间件写 Outbox 失败、消费事件失败均记录 Error 日志但不影响主流程（除消费端异常会进入死信）。

## 2. 健康检查

| 组件 | 端点 | 说明 |
| --- | --- | --- |
| Gateway | `GET /health` | 纯文本 `Healthy`，仅表示网关存活 |
| 每个服务 | `GET /health/live` | 存活探针，不检查依赖 |
| 每个服务 | `GET /health/ready` | 就绪探针，包含 `database` 检查（`Healthy`/`Unhealthy`） |
| Docker Compose | `curl -f http://localhost:8080/health/live` | 服务健康检查（15s 间隔，5 次重试，15s 启动宽限） |

Swagger：Development 环境各服务 `/swagger`（`http://localhost:5101/swagger` … `5107/swagger`）。

## 3. 端口与依赖

| 服务 | 端口 | 关键依赖（运行时） |
| --- | --- | --- |
| Gateway | 5100（Compose 8080） | 7 个上游服务 |
| Identity | 5101 | Authorization（登录权限投影、角色分配）、Organization（部门名称）、RabbitMQ（事件） |
| Notification | 5102 | Identity（发送者名称）、RabbitMQ（注册事件） |
| Authorization | 5103 | Identity（令牌版本递增）、Organization（部门树）、RabbitMQ |
| Organization | 5104 | Identity（当前用户部门）、Authorization（数据范围）、RabbitMQ |
| Settings | 5105 | Identity/Authorization/Organization/Audit 内部统计接口、RabbitMQ |
| Audit | 5106 | Identity（用户范围过滤）、Authorization（数据范围）、RabbitMQ（审计事件） |
| Files | 5107 | RabbitMQ（审计事件 Outbox） |
| RabbitMQ | 5672 / 15672 | — |

本地多进程运行时服务全部监听 `localhost` 对应端口；Compose 中通过容器名互访。

## 4. 事件排查（Outbox / Inbox / 死信）

- **Outbox 未投递**：查询各服务 SQLite 的 `outbox_messages`：
  ```sql
  SELECT Id, EventType, OccurredAt, ProcessedAt, Attempts, LastError FROM outbox_messages WHERE ProcessedAt IS NULL;
  ```
  常见原因：RabbitMQ 未启动/账号错误（`LastError` 记录异常）；`Messaging:Provider` 为 `InMemory`（本地多进程时事件不会离开本进程）。
- **重复消费/幂等**：`inbox_messages` 按 `EventId` 主键去重；重复投递会在消费前被 `IInboxGuard` 跳过。
- **死信队列**：RabbitMQ 队列 `chet.<service>.<EventType>.dlq`（如 `chet.notification.userregisteredintegrationevent.dlq`、`chet.audit.auditlogrecordedintegrationevent.dlq`）保存消费异常的消息，可在管理台 `http://localhost:15672` 查看并重放。
- **审计日志缺失**：确认 Audit 服务存活且已消费；本地多进程 InMemory 模式下其他服务事件不会到达 Audit；先用 Compose/RabbitMQ 验证完整链路。Identity 登录日志由 `AuthService` 写 Outbox，同样需要事件链路。

## 5. 常见问题

| 现象 | 原因与处理 |
| --- | --- |
| 网关 404 `/api/v1/...` | 路径不在路由表；核对 [API 网关](../architecture/gateway.md) 路由前缀（如 `/api/v1/auth/**`、`/api/v1/auditlogs/**`、`/uploads/**`） |
| 网关 502/504 | 目标服务未启动、端口不一致或 `ReverseProxy:Clusters` 地址错误；查看目标服务日志与 `/health/ready` |
| 登录返回 `success=false`“验证码错误或已过期” | 验证码默认开启；先调用 `GET /api/v1/auth/captcha` 并携带 `captchaId/captchaCode`，或本地测试设置 `AppSettings__Captcha__Enabled=false` |
| 登录返回“邮箱或密码错误”且正确密码也失败 | 连续失败 5 次已锁定 15 分钟；由管理员调用 `POST /api/v1/users/{id}/unlock` |
| 登录/用户列表 500 | Identity 依赖 Authorization/Organization 内部接口；确认 Authorization、Organization 已启动并可访问（`Services__*__BaseUrl`） |
| 接口 401 | 令牌过期/缺失；`token_version` 与数据库不一致（改密、登出、角色变更、强制下线后旧令牌失效）；检查 `Authorization` 头 |
| 接口 403 | 缺少权限码（需要 `admin` 角色或对应 `permission` 声明）；或用户处于强制改密状态（仅允许改密/资料/登出路径，提示“密码已过期或需要修改”） |
| 改密后立即请求返回 401 | 改密会递增 `token_version` 并使旧令牌失效，前端应使用新登录令牌 |
| 仪表盘统计为 0 | Settings 未配置或无法访问 Identity/Authorization/Organization/Audit 的 `Services:*:BaseUrl`；检查 Settings 日志与各服务 `/health/ready` |
| 通知列表 `senderName` 为空 | Identity `internal/users/{id}/basic` 不可达；确认 Identity 已启动及 `Services:Identity:BaseUrl` |
| 审计分页 403/空 | 需要 `system:audit:list` 权限；非 `All` 数据权限用户只能看到自己及可见部门用户日志；确认 Authorization 数据范围接口可用 |
| 文件上传 400 | 扩展名不在白名单、文件头签名与扩展名不匹配、为空或超过 10MB |
| `/uploads/{name}` 401 | 未携带 `Authorization` 头且缺少有效的 `expires+sig` 签名；使用 `FileDto.FileUrl` 或调用 `GET /api/v1/files/file-url` 获取签名 URL |
| `/uploads/{name}` 404 | 文件已被删除、`Storage:UploadsPath` 不一致或多实例使用本地磁盘；确认 Files 服务静态目录配置与网关 `/uploads` 路由 |
| 本地多进程无事件 | 默认 `Messaging:Provider=InMemory`，跨进程需 RabbitMQ 或使用 Docker Compose |
| 检查端口占用 | `netstat -ano | findstr "5100 5101 5102 5103 5104 5105 5106 5107"` |

## 6. 本地快速诊断

```powershell
# 启动后检查网关与各服务健康（网关为 /health，服务为 /health/live）
Invoke-WebRequest "http://localhost:5100/health" -UseBasicParsing | Select-Object StatusCode
5101..5107 | ForEach-Object { Invoke-WebRequest "http://localhost:$($_)/health/live" -UseBasicParsing -ErrorAction SilentlyContinue | Select-Object StatusCode }
```

```bash
# 查看容器状态与健康
docker compose ps
docker compose logs --tail=200 identity authorization audit
```
