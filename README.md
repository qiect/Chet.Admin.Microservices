# Chet.Admin.Microservices

<p align="center">
  <strong>基于 .NET 10 的完整后台微服务模板（YARP + Clean Architecture + Outbox/Inbox + RabbitMQ）</strong>
</p>

<p align="center">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet">
  <img alt="YARP" src="https://img.shields.io/badge/Gateway-YARP-512BD4">
  <img alt="RabbitMQ" src="https://img.shields.io/badge/Messaging-RabbitMQ-FF6600?logo=rabbitmq">
  <img alt="License" src="https://img.shields.io/badge/license-MIT-green.svg">
</p>

<p align="center">
  <a href="#快速开始">快速开始</a> ·
  <a href="./docs/architecture/overview.md">架构总览</a> ·
  <a href="./docs/README.md">完整文档</a> ·
  <a href="#项目结构">项目结构</a>
</p>

---

## 简介

`Chet.Admin.Microservices` 是基于 **.NET 10** 的后台管理微服务模板，包含统一网关、七个可独立运行与存储的业务服务、共享构建块、跨服务契约以及内置的 Vue 管理端：

- **API Gateway**（`apps/gateway`）：YARP 反向代理、CORS、限流、真实客户端 IP 还原、`X-Correlation-Id` 透传、统一入口。
- **七个可独立运行的服务**（`services/*`）：

| 服务 | 端口 | 独立 SQLite | 核心能力 |
| --- | --- | --- | --- |
| `identity` | 5101 | `identity.db` | 验证码、登录/锁定、JWT + 刷新令牌轮换、登出、`user-info`、权限码 `codes`、资料与改密、强制改密、用户管理、在线用户与强制下线 |
| `authorization` | 5103 | `authorization.db` | 角色 CRUD、菜单/按钮与菜单树、角色菜单分配、数据权限（All/Self/Dept/DeptAndChild/Custom）、用户角色与访问权限投影 |
| `organization` | 5104 | `organization.db` | 部门 CRUD、部门树、数据权限过滤、内部部门目录与统计 |
| `settings` | 5105 | `settings.db` | 字典管理（类型/项/按编码取项）、仪表盘统计/趋势/最近日志（聚合各服务内部接口） |
| `notification` | 5102 | `notification.db` | 通知公告 CRUD、我的通知、未读数、已读/全部已读、删除；消费用户注册事件生成欢迎通知 |
| `audit` | 5106 | `audit.db` | 消费审计事件（Inbox 幂等）落库、数据范围内的分页查询、按时间清理、仪表盘聚合数据 |
| `files` | 5107 | `files.db` + `uploads/` | 上传（10MB、扩展名白名单、文件头签名）、列表、详情、下载、删除、静态 `/uploads` 托管 |

- **共享 BuildingBlocks**（`packages/building-blocks`）：
  - `Chet.Admin.BuildingBlocks`：实体/聚合根基类。
  - `Chet.Admin.BuildingBlocks.Application`：用例抽象、集成事件与事件总线、分页模型、统一异常、JWT 配置。
  - `Chet.Admin.BuildingBlocks.Infrastructure`：共享 `ChetDbContext`（Outbox/Inbox 表）、Outbox 投递器、InMemory/RabbitMQ 事件总线、Inbox 幂等守卫、迁移辅助。
  - `Chet.Admin.BuildingBlocks.Web`：统一主机配置（Serilog、健康检查、ApiVersioning、Swagger、JWT 认证）、`ApiResponse`/`PaginatedResponse` 契约、`ValidationFilter`、权限策略（`[RequirePermission]`）、强制改密与审计中间件、内部接口令牌校验。
- **跨服务契约**（`packages/contracts`）：`Identity.Contracts`、`Authorization.Contracts`、`Organization.Contracts`、`Audit.Contracts`，包含集成事件与内部接口 DTO。
- **管理端**（`apps/admin-web`，Vben Admin 5.7）：经网关访问后端，接口路径统一为 `/api/v1/**`（如 `/api/v1/auth/**`、`/api/v1/users/**`、`/api/v1/roles/**`），响应统一为 `{ statusCode, success, message, timestamp, data }`，分页为 `data.items + data.metadata.totalCount`；开发代理已指向网关 `http://localhost:5100`。

### 内置种子数据

- 部门：`总公司`（Id=1）→ `技术部`（Id=2）、`运营部`（Id=3）
- 角色：`admin`（Id=1，数据权限 All）、`user`（Id=2，数据权限 Self）
- 菜单/按钮、字典（`menu_type`、`status`、`user_status`、`gender`、`yes_no`）、角色菜单与用户角色
- 用户：`admin@example.com / Admin@123`（超级管理员，Id=1）、`user@example.com / User@123`（普通用户，Id=2）
- 审计：近 7 天登录日志（固定随机种子，供仪表盘趋势展示）

## 项目结构

```text
Chet.Admin.Microservices/
├── Chet.Admin.Microservices.slnx        # 全仓库统一解决方案
├── Directory.Build.props                # 统一分析器/可空/警告即错误
├── Directory.Packages.props             # 中央包版本管理
├── global.json                          # .NET SDK 10.0.300
├── docker-compose.yml                   # gateway + 7 服务 + rabbitmq
├── .env.example
├── apps/
│   ├── gateway/                         # Chet.Admin.Gateway（YARP）
│   └── admin-web/                       # Vben Admin 5.7 Monorepo（管理端）
├── services/
│   ├── identity/                        # 四层 + tests + slnx + Dockerfile
│   ├── authorization/
│   ├── organization/
│   ├── settings/
│   ├── notification/
│   ├── audit/
│   └── files/
├── packages/
│   ├── building-blocks/                 # Core / Application / Infrastructure / Web
│   └── contracts/                       # Identity / Authorization / Organization / Audit
├── deploy/                              # 部署边界说明
├── docs/                                # architecture / development / reference / operations
├── tools/verify-stack.ps1               # 一键构建测试 + 七服务网关冒烟
├── tools/rename/                        # 模板重命名工具（Node 零依赖）
└── .github/workflows/ci.yml
```

## 核心特性

- **完整后台能力**：认证、用户、角色、菜单、部门、字典、仪表盘、通知、审计、文件均由对应微服务提供，网关统一暴露 `/api/v1/**` 接口。
- **认证与安全**：Identity 签发 JWT（`sub`、`name`、`email`、`role`、`permission`、`token_version`、`must_change_password`）；各服务校验签名/签发方/受众/有效期；BCrypt 密码；刷新令牌仅存 SHA-256 摘要并轮换；登录失败锁定；强制改密拦截；`[RequirePermission]` 权限码校验（`admin` 角色或 `permission` 声明）。
- **服务间协作**：同步内部接口（`/internal/*`，携带 `X-Internal-Token`，不经网关暴露）用于访问权限投影、数据权限解析、部门目录、用户统计与仪表盘聚合；异步事件（Outbox + RabbitMQ + Inbox）用于审计日志与注册欢迎通知。
- **数据权限**：角色数据权限支持 `All`、`Self`、`Dept`、`DeptAndChild`、`Custom`，用户、部门、审计与在线用户查询按当前用户范围过滤。
- **可靠事件**：业务写入与 Outbox 同事务提交；RabbitMQ topic exchange `chet.events` + 死信 `chet.events.dlx`；消费端 Inbox 幂等；本地/测试可切 InMemory。
- **统一响应契约**：`{ statusCode, success, message, timestamp, data }`；分页 `data.items + data.metadata.{pageNumber,pageSize,totalCount,totalPages}`；校验错误返回 `success=false` + `errors`。
- **可观测与运维**：`/health/live`、`/health/ready`（数据库检查）、Serilog 结构化日志、Swagger（Development）、Dockerfile 与 Compose 一键编排。
- **测试与冒烟**：41 个单测/集成测试覆盖 7 个服务；`tools/verify-stack.ps1` 启动全部服务经网关做端到端冒烟。

## 快速开始

### 环境要求

- .NET SDK 10.0+（`global.json` 固定 10.0.300）
- 可选：Docker / Docker Compose（RabbitMQ 与完整容器编排）
- 前端：Node.js 20+、pnpm 9

### 改为自己的公司与项目名

模板默认以 `Chet.Admin` 命名。首次下载后可用 `tools/rename`（Node 零依赖）一次性替换命名空间、项目/文件/文件夹名、容器与队列前缀、前端标题：

```bash
# 先预览（只读，不写入）
node tools/rename/bin.mjs --dry-run --name MyApp.Admin --github mycompany/MyApp.Admin
# 确认后执行（默认执行 dotnet build 校验，失败且工作区干净时可回滚）
node tools/rename/bin.mjs --name MyApp.Admin --github mycompany/MyApp.Admin
```

不带参数运行 `node tools/rename/bin.mjs` 进入交互式问答；更多参数见 `--help`。

### 构建与测试

```bash
dotnet restore Chet.Admin.Microservices.slnx -p:RestoreDisableParallel=true -m:1
dotnet build Chet.Admin.Microservices.slnx --no-restore -p:NuGetAudit=false -m:1
dotnet test Chet.Admin.Microservices.slnx --no-restore --no-build -p:NuGetAudit=false -m:1
```

PowerShell 一键构建、测试并启动七服务经网关冒烟：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\verify-stack.ps1
```

### 本地运行（多进程）

分别启动各服务与网关（默认读取 `appsettings.json` 的端口；本地默认 `Messaging:Provider=InMemory`，跨进程事件请用 Compose/RabbitMQ）：

```bash
dotnet run --project services/identity/src/Chet.Admin.Identity.Api        # :5101
dotnet run --project services/authorization/src/Chet.Admin.Authorization.Api  # :5103
dotnet run --project services/organization/src/Chet.Admin.Organization.Api    # :5104
dotnet run --project services/settings/src/Chet.Admin.Settings.Api        # :5105
dotnet run --project services/notification/src/Chet.Admin.Notification.Api  # :5102
dotnet run --project services/audit/src/Chet.Admin.Audit.Api              # :5106
dotnet run --project services/files/src/Chet.Admin.Files.Api              # :5107
dotnet run --project apps/gateway/src/Chet.Admin.Gateway                  # :5100
```

服务本身无状态依赖启动顺序（Identity 登录时会调用 Authorization 获取权限），确保 Authorization/Organization 已启动后再登录。

### 通过网关调用

```bash
# 登录（种子管理员；验证码默认开启，测试时可设 AppSettings__Captcha__Enabled=false）
curl -X POST http://localhost:5100/api/v1/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@example.com","password":"Admin@123"}'

# 当前用户信息 / 权限码 / 个人资料
curl http://localhost:5100/api/v1/auth/user-info -H "Authorization: Bearer <accessToken>"
curl http://localhost:5100/api/v1/auth/codes     -H "Authorization: Bearer <accessToken>"
curl http://localhost:5100/api/v1/auth/profile   -H "Authorization: Bearer <accessToken>"

# 角色 / 部门 / 字典 / 仪表盘 / 通知 / 审计 / 文件
curl "http://localhost:5100/api/v1/users/paged?pageNumber=1&pageSize=10" -H "Authorization: Bearer <accessToken>"
curl "http://localhost:5100/api/v1/roles/paged" -H "Authorization: Bearer <accessToken>"
curl "http://localhost:5100/api/v1/departments/tree" -H "Authorization: Bearer <accessToken>"
curl "http://localhost:5100/api/v1/dictionaries/code/menu_type" -H "Authorization: Bearer <accessToken>"
curl "http://localhost:5100/api/v1/dashboard/stats" -H "Authorization: Bearer <accessToken>"
curl "http://localhost:5100/api/v1/notifications/my?pageNumber=1&pageSize=10" -H "Authorization: Bearer <accessToken>"
curl "http://localhost:5100/api/v1/auditlogs/paged?pageNumber=1&pageSize=10" -H "Authorization: Bearer <accessToken>"
curl "http://localhost:5100/api/v1/files?pageNumber=1&pageSize=10" -H "Authorization: Bearer <accessToken>"
```

各服务 Swagger（Development）：`http://localhost:5101/swagger` … `http://localhost:5107/swagger`。完整端点、权限码与响应模型见 [API 参考](./docs/reference/api.md)。

### 前端开发

```bash
cd apps/admin-web
pnpm install
pnpm dev
```

`apps/admin-web/apps/web-antd/vite.config.ts` 已将 `/api` 与 `/uploads` 代理到网关 `http://localhost:5100`，前端统一以 `/api/v1` 作为接口基础路径。

### Docker Compose（含 RabbitMQ）

```bash
cp .env.example .env
# 设置 JWT_SECRET_KEY（≥32 字符）、INTERNAL_SERVICE_TOKEN 以及 RabbitMQ 账号密码
docker compose up --build
```

网关地址 `http://localhost:8080`，RabbitMQ 管理台 `http://localhost:15672`。Compose 中 7 个服务使用 RabbitMQ 跨进程投递事件：审计日志事件由任意服务的写操作经 Outbox 发布并被 Audit 消费；创建用户经 Outbox 发布 `UserRegisteredIntegrationEvent`，Notification 消费后生成欢迎通知。

## 配置要点

| 配置项 | 说明 |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | 各服务独立数据库连接（默认 SQLite 文件） |
| `Jwt:Issuer` / `Jwt:Audience` / `Jwt:SecretKey` | 全服务统一；`SecretKey` ≥ 32 字符，Production 必须通过环境变量注入 |
| `AppSettings:PasswordPolicy` / `Captcha` / `LoginLockout` | Identity：密码策略、验证码开关、登录失败锁定时长 |
| `Services:*:BaseUrl` | 服务间同步内部接口地址（Identity/Authorization/Organization/Audit/Notification） |
| `Internal:SharedToken` | 服务间内部接口共享令牌（`X-Internal-Token`）；Production 未配置将拒绝所有 `/internal` 请求，Compose 经 `INTERNAL_SERVICE_TOKEN` 注入 |
| `Storage:UploadsPath` / `Storage:DownloadUrlTtlMinutes` | Files：上传目录；签名下载 URL 有效期（默认 7 天） |
| `Messaging:ServiceName` / `Provider` / `RabbitMq:*` / `Outbox:*` | 事件总线与 Outbox 配置 |
| `ReverseProxy:*` | 网关路由与集群地址（Compose 通过环境变量覆盖） |
| `Cors:AllowedOrigins` / `RateLimiting:*` | 网关跨域与限流 |

## 文档

| 分类 | 文档 | 说明 |
| --- | --- | --- |
| 架构 | [架构总览](./docs/architecture/overview.md) | 服务边界、数据所有权、同步/异步协作、目录结构 |
| 架构 | [共享构建块](./docs/architecture/building-blocks.md) | 统一响应、权限、审计/改密中间件、Outbox/Inbox |
| 架构 | [事件驱动与消息](./docs/architecture/messaging.md) | 事件契约、RabbitMQ 拓扑、幂等与死信 |
| 架构 | [API 网关](./docs/architecture/gateway.md) | 路由表、CORS、限流、correlationId |
| 开发 | [快速开始](./docs/development/getting-started.md) | 环境、构建测试、本地启动、Compose、冒烟脚本 |
| 开发 | [服务开发规范](./docs/development/service-development.md) | 分层、接口契约、EF 迁移、新增服务步骤 |
| 开发 | [测试指南](./docs/development/testing.md) | 单测/集成测试清单、隔离策略、verify-stack |
| 参考 | [API 参考](./docs/reference/api.md) | 全部端点、权限码、响应契约、前端接入 |
| 参考 | [配置参考](./docs/reference/configuration.md) | 配置项与生产安全约束 |
| 运维 | [部署指南](./docs/operations/deployment.md) | 镜像、Compose、数据卷、迁移与发布清单 |
| 运维 | [可观测性与排错](./docs/operations/observability.md) | 日志、健康检查、Outbox/Inbox/死信排查 |

## 开源致谢

- 前端框架：[Vue Vben Admin](https://github.com/vbenjs/vue-vben-admin)（MIT）
- 网关：[YARP](https://github.com/dotnet/yarp)
- 消息队列：[RabbitMQ](https://www.rabbitmq.com/)

## License

本项目采用 [MIT](./LICENSE) 协议。
