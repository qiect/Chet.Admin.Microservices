# 快速开始

## 1. 环境要求

- .NET SDK 10.0+（`global.json` 固定 `10.0.300`，`rollForward: latestFeature`）
- 可选：Docker / Docker Compose（RabbitMQ 与完整容器编排）
- 前端：Node.js 20+、pnpm 9
- EF Core CLI（仅生成迁移时需要）：`dotnet tool install --global dotnet-ef --version 10.0.15`

## 2. 构建与测试

```bash
dotnet restore Chet.Admin.Microservices.slnx -p:RestoreDisableParallel=true -m:1
dotnet build Chet.Admin.Microservices.slnx --no-restore -p:NuGetAudit=false -m:1
dotnet test Chet.Admin.Microservices.slnx --no-restore --no-build -p:NuGetAudit=false -m:1
```

- 仓库开启“警告即错误”，任何编译警告都会导致构建失败。
- 每个服务也有独立解决方案（`services/<svc>/Chet.Admin.<Name>.slnx`），可单独打开/构建。

## 3. 一键冒烟

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\verify-stack.ps1
powershell -ExecutionPolicy Bypass -File .\tools\verify-stack.ps1 -SkipBuild   # 跳过还原/构建/测试
```

脚本行为：

1. 还原、构建、运行全部测试（除非 `-SkipBuild`）。
2. 以临时 SQLite 文件与临时上传目录启动七个服务（`ASPNETCORE_ENVIRONMENT=Development`，`AppSettings__Captcha__Enabled=false`）及网关。
3. 等待网关 `/health` 后经网关依次验证：管理员登录（`admin@example.com / Admin@123`）、`user-info`、`codes`、`profile`、用户分页、角色列表、菜单树、部门树、字典项、仪表盘统计/趋势、创建通知/我的通知/未读数、审计日志分页、文件列表与上传/下载/删除（存在 `curl.exe` 时）。
4. 清理全部后台进程、临时数据库与上传目录。

## 4. 本地多进程运行

分别在终端启动（默认 InMemory 事件总线；跨进程事件请使用 RabbitMQ 或 Compose）：

| 服务 | 端口 | 项目 | 健康检查 | Swagger（Development） |
| --- | --- | --- | --- | --- |
| Gateway | 5100 | `apps/gateway/src/Chet.Admin.Gateway` | `GET /health` | — |
| Identity | 5101 | `services/identity/src/Chet.Admin.Identity.Api` | `/health/live`、`/health/ready` | `/swagger` |
| Notification | 5102 | `services/notification/src/Chet.Admin.Notification.Api` | 同上 | `/swagger` |
| Authorization | 5103 | `services/authorization/src/Chet.Admin.Authorization.Api` | 同上 | `/swagger` |
| Organization | 5104 | `services/organization/src/Chet.Admin.Organization.Api` | 同上 | `/swagger` |
| Settings | 5105 | `services/settings/src/Chet.Admin.Settings.Api` | 同上 | `/swagger` |
| Audit | 5106 | `services/audit/src/Chet.Admin.Audit.Api` | 同上 | `/swagger` |
| Files | 5107 | `services/files/src/Chet.Admin.Files.Api` | 同上 | `/swagger` |

```bash
dotnet run --project services/identity/src/Chet.Admin.Identity.Api
dotnet run --project services/authorization/src/Chet.Admin.Authorization.Api
dotnet run --project services/organization/src/Chet.Admin.Organization.Api
dotnet run --project services/settings/src/Chet.Admin.Settings.Api
dotnet run --project services/notification/src/Chet.Admin.Notification.Api
dotnet run --project services/audit/src/Chet.Admin.Audit.Api
dotnet run --project services/files/src/Chet.Admin.Files.Api
dotnet run --project apps/gateway/src/Chet.Admin.Gateway
```

说明：

- 各服务默认 `appsettings.json` 的 `Services:*:BaseUrl` 指向本机 5101/5103/5104/5106。
- Identity 登录需要调用 Authorization（权限投影），因此请确保 Authorization 已启动；用户列表/资料回填需要 Organization 已启动；仪表盘/审计需要相应服务已启动。
- 本地默认 `Messaging:Provider=InMemory`，事件仅在进程内投递，因此多进程下 Audit 无法收到其他服务的审计事件、Notification 无法收到 Identity 的注册事件；需要验证事件链路时使用 Docker Compose（RabbitMQ）或为相关服务设置 `Messaging__Provider=RabbitMq` 与 `Messaging__RabbitMq__HostName`。
- 验证码默认开启（`AppSettings:Captcha:Enabled=true`）；本地自动化联调可设置环境变量 `AppSettings__Captcha__Enabled=false`。种子管理员 `admin@example.com / Admin@123`、普通用户 `user@example.com / User@123`。

## 5. 经网关调用示例

```bash
# 登录（ApiResponse 包装：{ statusCode, success, message, timestamp, data }）
curl -s -X POST http://localhost:5100/api/v1/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@example.com","password":"Admin@123"}'

# 携带 data.accessToken
curl -s http://localhost:5100/api/v1/auth/user-info -H "Authorization: Bearer <TOKEN>"
curl -s http://localhost:5100/api/v1/users/paged?pageNumber=1\&pageSize=10 -H "Authorization: Bearer <TOKEN>"
curl -s http://localhost:5100/api/v1/roles/paged?pageNumber=1\&pageSize=10 -H "Authorization: Bearer <TOKEN>"
curl -s http://localhost:5100/api/v1/departments/tree -H "Authorization: Bearer <TOKEN>"
curl -s http://localhost:5100/api/v1/dictionaries/code/menu_type -H "Authorization: Bearer <TOKEN>"
curl -s http://localhost:5100/api/v1/dashboard/stats -H "Authorization: Bearer <TOKEN>"
curl -s http://localhost:5100/api/v1/notifications/paged?pageNumber=1\&pageSize=10 -H "Authorization: Bearer <TOKEN>"
curl -s http://localhost:5100/api/v1/auditlogs/paged?pageNumber=1\&pageSize=10 -H "Authorization: Bearer <TOKEN>"
```

## 6. Docker Compose

```bash
cp .env.example .env
# 编辑 .env：设置 JWT_SECRET_KEY（≥32 字符）、RabbitMQ 账号密码、GATEWAY_PORT、FRONTEND_ORIGIN
docker compose up --build
```

- 网关：`http://localhost:8080`
- RabbitMQ 管理台：`http://localhost:15672`
- 数据卷：`identity-data`、`notification-data`、`authorization-data`、`organization-data`、`settings-data`、`audit-data`、`files-data`（每个服务 `/data`，SQLite 文件与 Files 上传目录均持久化）。
- 服务间通过容器名访问（`http://authorization:8080` 等），`Services__*__BaseUrl` 由 Compose 环境变量注入。

## 7. 前端开发

```bash
cd apps/admin-web
pnpm install
pnpm dev
```

- `apps/web-antd/.env.development` 中 `VITE_GLOB_API_URL=/api/v1`。
- `apps/web-antd/vite.config.ts` 已将 `/api` 与 `/uploads` 代理到网关 `http://localhost:5100`。
- 前端接口统一以 `/api/v1` 为基础路径（如 `/auth/login`、`/users/paged`、`/roles`、`/departments/tree`、`/notifications/paged`、`/auditlogs/paged`、`/files`、`/dashboard/stats`），由网关按前缀分发到对应服务。
