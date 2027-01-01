# 架构总览

## 1. 定位

`Chet.Admin.Microservices` 是基于 **.NET 10** 的后台管理微服务模板，包含统一网关、七个可独立运行且独立存储的服务、共享构建块、跨服务契约与内置 Vue 管理端：

- 统一入口网关（YARP）
- 七个服务：Identity、Authorization、Organization、Settings、Notification、Audit、Files
- 共享内核、统一 Web 能力与消息基础设施（Outbox + Inbox + RabbitMQ/InMemory）
- 每服务独立数据库、EF Migrations、解决方案、Dockerfile 与测试
- 内置管理端（`apps/admin-web`，Vben Admin 5.7）
- 本地 Compose 编排（含 RabbitMQ）与 CI 流水线

模板默认使用 SQLite 以开箱即用；生产部署时将各服务的数据库替换为独立服务端数据库即可，服务边界、数据所有权与契约保持不变。

## 2. 逻辑架构

```text
Client / apps/admin-web
        │ HTTP + Bearer JWT + X-Correlation-Id
        ▼
┌─────────────────────────────────────────────────────────────┐
│ apps/gateway (Chet.Admin.Gateway / YARP)                    │
│ 路由（/api/v1 前缀）· CORS · 限流 · correlationId · 健康检查 │
└──┬───────────┬────────────┬────────────┬────────────┬───────┘
   │/api/v1/   │/api/v1/    │/api/v1/    │/api/v1/    │/api/v1/
   │auth,users │roles,menus │departments │dictionaries│notifications
   │onlineusers│            │            │/dashboard  │auditlogs,files,/uploads
   ▼           ▼            ▼            ▼            ▼
┌────────┐ ┌─────────────┐ ┌────────────┐ ┌──────────┐ ┌──────────────┐
│identity│ │authorization│ │organization│ │ settings │ │notification  │
│ :5101  │ │   :5103     │ │   :5104    │ │  :5105   │ │   :5102      │
└──┬─────┘ └──────┬──────┘ └─────┬──────┘ └────┬─────┘ └──────▲───────┘
   │              │              │             │              │
   │ 同步内部接口 /internal/*（访问权限、数据范围、部门目录、统计）│
   └──────────────┴──────────────┴─────────────┘              │
                                                              │
┌────────┐ ┌────────┐                                         │
│ audit  │ │ files  │◀── 静态 /uploads 与文件 API              │
│ :5106  │ │ :5107  │                                         │
└───▲────┘ └────────┘                                         │
    │                                                          │
    │  异步事件（Outbox → RabbitMQ topic exchange chet.events）  │
    └──────────────────────────────────────────────────────────┘
```

## 3. 服务与数据所有权

| 单元 | 路径 | 职责 | 数据所有权 |
| --- | --- | --- | --- |
| Gateway | `apps/gateway` | 统一入口、路由转发、CORS、限流、链路头透传 | 无状态 |
| Identity | `services/identity` | 验证码、登录/锁定、JWT 与刷新令牌、登出、`user-info`/`codes`、资料、改密、强制改密、用户 CRUD/角色/解锁、在线用户与强制下线 | `users`、outbox/inbox |
| Authorization | `services/authorization` | 角色 CRUD、数据权限、菜单与按钮、菜单树/我的菜单、角色菜单、用户角色分配、访问权限投影 | `roles`、`menus`、`role_menus`、`user_roles`、`role_data_scope_depts`、outbox/inbox |
| Organization | `services/organization` | 部门 CRUD、部门树、数据权限过滤、内部部门目录/统计 | `departments`、outbox/inbox |
| Settings | `services/settings` | 字典类型/项维护、按编码取启用项、仪表盘统计/趋势/最近日志（聚合调用） | `dictionaries`、outbox/inbox |
| Notification | `services/notification` | 通知公告 CRUD、我的通知、未读数、已读/全部已读、删除、注册事件欢迎通知 | `notifications`、`notification_recipients`、outbox/inbox |
| Audit | `services/audit` | 消费审计事件落库（Inbox 幂等）、数据范围内分页查询、按时间清理、仪表盘 summary/trend/recent-logs | `audit_logs`、outbox/inbox |
| Files | `services/files` | 上传校验（10MB/白名单/文件头签名）、列表、详情、下载、删除、`/uploads` 静态托管 | `files`、上传目录 |
| Frontend | `apps/admin-web` | Vben Admin 5.7 管理端，经网关访问后端接口 | 无 |
| Building Blocks | `packages/building-blocks` | 领域基类、消息抽象、Outbox/Inbox、统一 Web 能力 | 无 |
| Contracts | `packages/contracts` | 集成事件与内部接口 DTO，禁止放领域实体或 EF 模型 | 无 |

### 服务自治约束

1. 每个服务拥有独立解决方案、独立 `DbContext`、独立数据库与迁移历史。
2. 禁止跨服务共享 EF 实体、`DbContext` 或数据库连接；跨服务数据通过同步内部接口或事件获取。
3. JWT 由各服务共享 `Jwt` 配置独立验签；`token_version` 与强制下线黑名单在 Identity 校验，其他服务短时信任令牌（默认 30 分钟）。
4. 共享包只包含技术能力与稳定契约，不包含业务规则。

## 4. 同步协作（内部接口）

内部接口统一以 `/internal/...` 开头，`[AllowAnonymous]`，仅由服务间调用，**不由网关暴露**；调用方需携带与 `Internal:SharedToken` 一致的 `X-Internal-Token` 请求头（Development 未配置时放行，Production 未配置时拒绝）：

| 调用方 | 被调用方 | 端点 | 用途 |
| --- | --- | --- | --- |
| Identity | Authorization | `GET internal/users/{id}/access`、`GET internal/roles`、`POST internal/users/roles/batch`、`PUT/DELETE internal/users/{id}/roles`、`GET internal/users/{id}/data-scope` | 登录/刷新签发权限声明、用户映射角色、创建用户分配角色、数据范围过滤 |
| Identity | Organization | `GET internal/departments` | 用户列表回填部门名称 |
| Authorization | Identity | `POST internal/users/token-version/bump` | 角色/菜单/数据范围变更后使相关用户令牌失效 |
| Authorization | Organization | `GET internal/departments` | 解析 `DeptAndChild` 数据范围的部门子树 |
| Organization | Identity | `GET internal/users/{id}/basic` | 获取当前用户所属部门 |
| Organization | Authorization | `GET internal/users/{id}/data-scope?departmentId=` | 部门查询/操作的数据范围 |
| Notification | Identity | `GET internal/users/{id}/basic` | 通知列表回填发送者名称 |
| Audit | Identity | `GET internal/users/{id}/basic`、`POST internal/users/ids-by-filter` | 数据范围用户过滤 |
| Audit | Authorization | `GET internal/users/{id}/data-scope` | 审计日志数据范围 |
| Settings | Identity / Authorization / Organization / Audit | `internal/users/count`、`internal/stats`、`internal/departments/count`、`internal/audit/dashboard/summary|trend|recent-logs` | 仪表盘聚合 |

外部客户端**无法**经网关访问这些路径；生产环境建议通过网络策略限制仅服务间可达。

## 5. 异步事件

| 事件 | 发布方 | 消费方 | 作用 |
| --- | --- | --- | --- |
| `UserRegisteredIntegrationEvent` | Identity（用户创建后写入 Outbox） | Notification | 幂等生成“欢迎加入”站内通知（含接收人记录） |
| `AuditLogRecordedIntegrationEvent` | 所有服务的审计中间件（写操作）与 Identity 登录/失败登录 | Audit | 幂等持久化操作日志；`DELETE /api/v1/auditlogs/clear` 等操作也会被审计 |

事件经 `OutboxPublisher<TDbContext>` 发布到 RabbitMQ（`chet.events` / `chet.events.dlx`），消费端以 Inbox 表按 `eventId` 去重。详见 [事件驱动与消息](./messaging.md)。

## 6. 仓库目录结构

```text
Chet.Admin.Microservices/
├── Chet.Admin.Microservices.slnx        # 全仓库统一解决方案
├── Directory.Build.props                # 警告即错误、可空、分析器
├── Directory.Packages.props             # 中央包版本管理
├── global.json                          # .NET SDK 10.0.300
├── docker-compose.yml                   # gateway + 7 服务 + rabbitmq
├── apps/
│   ├── gateway/                         # YARP 网关
│   └── admin-web/                       # Vben Admin 5.7 管理端
├── services/
│   ├── identity/  authorization/  organization/  settings/
│   ├── notification/  audit/  files/
│   │   ├── Chet.Admin.<Service>.slnx
│   │   ├── Dockerfile
│   │   ├── src/Chet.Admin.<Service>.{Api,Application,Domain,Infrastructure}/
│   │   └── tests/（identity/notification/audit/files 含 UnitTests + IntegrationTests；
│   │             authorization/organization/settings 含 IntegrationTests）
├── packages/
│   ├── building-blocks/src/Chet.Admin.BuildingBlocks{,.Application,.Infrastructure,.Web}/
│   └── contracts/src/Chet.Admin.{Identity,Authorization,Organization,Audit}.Contracts/
├── deploy/README.md
├── docs/
├── tools/verify-stack.ps1
└── .github/workflows/ci.yml
```

## 7. 服务四层结构与依赖方向

```text
Api ──▶ Application ──▶ Domain
 │          ▲
 └──▶ Infrastructure ──┘
Api/Infrastructure ──▶ BuildingBlocks.Web / BuildingBlocks.Infrastructure
Application ──▶ BuildingBlocks.Application + Contracts
Domain ──▶ BuildingBlocks（Core）
```

| 层 | 职责 | 禁止 |
| --- | --- | --- |
| `Domain` | 实体与不变式 | 引用 EF Core、ASP.NET Core、RabbitMQ、日志实现 |
| `Application` | 用例服务、DTO、验证器、端口接口（HTTP 目录客户端、令牌服务等）、`IXxxDbContext` | 引用 Infrastructure / Api；访问其他服务数据库 |
| `Infrastructure` | EF Core `DbContext`、迁移、HTTP 客户端实现、事件消费者、种子数据、DI 组合 | 包含业务规则；读写其他服务的表 |
| `Api` | 控制器（对外 `api/v1` 与内部 `internal`）、认证授权元数据、组合根 | 承载业务逻辑 |

## 8. 请求处理流程

1. 客户端携带 JWT 访问网关，网关按路径前缀匹配路由（如 `/api/v1/roles/**` → Authorization）并转发，附加 CORS/限流/`X-Correlation-Id`。
2. 服务执行 JWT 认证；Identity 额外校验用户存在、`token_version` 与强制下线黑名单，并读取 `MustChangePassword`。
3. 授权：`[Authorize]` + `[RequirePermission("code")]`（`admin` 角色或 JWT `permission` 声明命中即通过）。
4. 强制改密：`must_change_password=true`（或 Identity 数据库标记）时仅允许认证/资料/改密/登出相关端点，其余返回 403。
5. 控制器模型校验（FluentValidation `ValidationFilter`，错误返回 `ValidationErrorResponse`）、调用 Application 用例；HTTP 目录客户端访问其他服务内部接口。
6. 写操作经 `AuditLogMiddleware` 脱敏请求体并写入 Outbox（与业务共享 DbContext），由后台投递器发布 `AuditLogRecordedIntegrationEvent`。
7. 异常由 `ExceptionHandlingMiddleware` 转换为统一 `ApiResponse` 错误响应。
8. 响应统一为 `{ statusCode, success, message, timestamp, data }`；分页 `data` 为 `{ items, metadata }`。

## 9. 技术栈

| 领域 | 选型 |
| --- | --- |
| 运行时 | .NET 10 / C# 14 |
| 网关 | YARP Reverse Proxy 2.3 |
| Web | ASP.NET Core Controllers、Asp.Versioning 8.1、Swashbuckle 8.1、FluentValidation 11.9 |
| 认证 | JWT Bearer（HS256）、BCrypt.Net-Next 4.0 |
| 持久化 | EF Core 10 + SQLite（每服务独立文件，`DateTimeOffset` 统一转 UTC ticks） |
| 消息 | RabbitMQ.Client 6.8（topic exchange + 死信队列），本地/测试可切 InMemory |
| 日志 | Serilog 结构化控制台输出（Service / Environment / CorrelationId） |
| 测试 | xUnit 2.9 + `Microsoft.AspNetCore.Mvc.Testing` |

## 10. 演进方向

- 将 SQLite 替换为各服务独立的 PostgreSQL/MySQL，只需替换 Infrastructure 的 `UseSqlite` 与 Provider 包。
- 为内部接口引入 mTLS 双向认证与更细粒度的服务身份（当前已支持 `X-Internal-Token` 共享令牌）并强化网络隔离。
- 引入分布式令牌版本校验缓存，缩短跨服务强制下线生效延迟。
- 网关层聚合 OpenAPI、增加 JWT 预校验与按服务限流。
- 引入 OpenTelemetry 与集中日志平台；Compose 演进为 Kubernetes/Helm（独立 Deployment、Service、ConfigMap/Secret 与迁移 Job）。
