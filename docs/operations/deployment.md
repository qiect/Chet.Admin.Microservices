# 部署指南

## 1. 部署单元

| 单元 | 镜像构建文件 | 端口（容器） | 数据卷 |
| --- | --- | --- | --- |
| Gateway（YARP） | `apps/gateway/Dockerfile` | 8080 | — |
| Identity | `services/identity/Dockerfile` | 8080 | `identity-data:/data` |
| Notification | `services/notification/Dockerfile` | 8080 | `notification-data:/data` |
| Authorization | `services/authorization/Dockerfile` | 8080 | `authorization-data:/data` |
| Organization | `services/organization/Dockerfile` | 8080 | `organization-data:/data` |
| Settings | `services/settings/Dockerfile` | 8080 | `settings-data:/data` |
| Audit | `services/audit/Dockerfile` | 8080 | `audit-data:/data` |
| Files | `services/files/Dockerfile` | 8080 | `files-data:/data`（SQLite + `/data/uploads`） |
| RabbitMQ | `rabbitmq:3-management-alpine` | 5672 / 15672 | Compose 命名卷（生产建议持久化） |

所有 Dockerfile 为多阶段构建：SDK 镜像还原/发布，aspnet 运行时镜像运行，运行镜像安装 `curl` 供健康检查使用（`/health/live`）。

## 2. Docker Compose 编排

```bash
cp .env.example .env
# 必填：JWT_SECRET_KEY（≥32 字符）、INTERNAL_SERVICE_TOKEN
# 可选：JWT_ISSUER/JWT_AUDIENCE、RABBITMQ_USER/PASSWORD/PORT/MANAGEMENT_PORT、GATEWAY_PORT、FRONTEND_ORIGIN
docker compose up --build -d
docker compose ps
docker compose logs -f gateway identity audit
```

- 统一模板：`x-service-environment`（`ASPNETCORE_ENVIRONMENT=Production`、`Jwt__*`、`Internal__SharedToken`、`Messaging__Provider=RabbitMq`、RabbitMQ 账号）与 `x-service-healthcheck`（`curl -f http://localhost:8080/health`）。
- 每个服务独立环境变量设置 `ConnectionStrings__DefaultConnection=Data Source=/data/<svc>.db` 与所需 `Services__*__BaseUrl`（容器名 + 8080）。
- Files 追加 `Storage__UploadsPath=/data/uploads`；Identity 与 Organization 名称相关 URL 指向 `http://authorization:8080`、`http://organization:8080` 等。
- 网关通过 `ReverseProxy__Clusters__<cluster>__Destinations__primary__Address=http://<svc>:8080/` 指向各服务，并 `depends_on` 全部七个服务健康后启动。
- Compose 中 RabbitMQ 已完成 7 个服务间的跨进程事件（欢迎通知与审计日志）。

## 3. 数据库迁移与初始化数据

- 每个服务启动时执行 `ApplyMigrationsAsync<TDbContext>()`（应用已提交的 EF Core 迁移并自动创建 `/data` 下 SQLite 文件）。
- 种子数据在首次启动且表为空时写入：
  - Identity：管理员 `admin@example.com / Admin@123`、普通用户 `user@example.com / User@123`。
  - Authorization：角色 `admin`/`user`、菜单/按钮、角色菜单、用户角色（Id 1/2 对应种子用户）。
  - Organization：`总公司`（Id=1）、`技术部`（Id=2）、`运营部`（Id=3）。
  - Settings：`menu_type`、`status`、`user_status`、`gender`、`yes_no` 字典。
  - Audit：近 7 天登录日志（固定随机种子，供仪表盘趋势展示）。
- 禁止在生产环境跳过迁移直接启动；多副本部署时应先执行一次迁移（或使用独立迁移 Job）再扩容。

## 4. 生产安全清单

- 设置强随机 `JWT_SECRET_KEY`（≥32 字符，不使用 `.env.example` 中的占位值；服务会拒绝开发默认密钥）。
- 设置强随机 `INTERNAL_SERVICE_TOKEN`（`Internal:SharedToken`）；Production 未配置时所有 `/internal/*` 请求会被拒绝。
- 覆盖默认种子口令（首次登录后修改管理员密码或通过环境初始化流程重置）。
- 显式配置 `Cors__AllowedOrigins__0` 为真实前端域名并启用 HTTPS 终止。
- 不对外暴露 RabbitMQ 管理端口与各服务内部端口（只暴露网关端口）。
- 限制网络访问：仅网关可访问 7 个服务的 8080 端口；`/internal/*` 仅允许服务间访问。
- Files 上传目录与 SQLite 数据卷做持久化与定期备份；生产大文件场景可替换为对象存储。
- 关注上游依赖健康：`docker compose ps` 各服务健康检查。

## 5. 发布前检查清单

1. `dotnet build Chet.Admin.Microservices.slnx -m:1` 0 错误 0 警告。
2. `dotnet test Chet.Admin.Microservices.slnx --no-build -m:1` 全部通过。
3. `powershell -ExecutionPolicy Bypass -File .\tools\verify-stack.ps1 -SkipBuild` 通过（本地端到端冒烟）。
4. `docker compose config` 无配置错误；`docker compose up --build` 全部服务 `healthy`。
5. 经网关验证登录、用户/角色/部门/字典/仪表盘/通知/审计/文件接口。
6. 备份现有数据卷后再升级（SQLite 文件与上传目录）。

## 6. 回滚与扩展

- **回滚**：应用镜像回滚到上一版本标签；数据库迁移为向前兼容设计时可直接回退镜像；若包含不可逆 schema 变更，使用升级前备份的数据卷恢复（`docker volume` 备份 `/data` 下的 `.db` 与 `uploads/`）。
- **扩展限制**：SQLite 为文件数据库、Files 使用本地磁盘、OnlineUser/验证码为进程内内存，当前适合单实例或小规模部署；多副本需要替换为服务端数据库、对象存储/共享存储与分布式缓存/会话。
- **演进路径**：将各服务 `UseSqlite` 替换为 PostgreSQL/MySQL（Infrastructure 层）、上传改为对象存储、事件消费者水平扩展（RabbitMQ 队列竞争消费已支持）、网关配置服务发现。
