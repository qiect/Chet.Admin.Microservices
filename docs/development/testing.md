# 测试指南

## 1. 测试资产总览

全部测试通过 `dotnet test Chet.Admin.Microservices.slnx --no-restore --no-build -m:1` 运行，共 41 个用例：

| 服务 | 测试项目 | 用例数 | 覆盖内容 |
| --- | --- | --- | --- |
| Identity | `UnitTests` | 11 | 密码哈希/策略校验、改密标记与有效期、验证码（一次性/大小写/不泄露明文/PNG 渲染）、登录 IP 限流、用户默认值与 `AssignId`、登录与用户创建验证器 |
| Identity | `IntegrationTests` | 4 | 管理员登录 → `user-info`/`codes`/`profile`、刷新令牌轮换与旧令牌失效、验证码端点、登录失败 5 次锁定与管理员解锁、用户创建（强制改密拦截/强制改密/旧令牌失效/重新登录无权限）、用户分页/更新/分配角色/强制下线/删除、校验错误 400 `errors`、未认证 401、健康检查 |
| Notification | `UnitTests` | 3 | 通知与接收人默认值、实例隔离 |
| Notification | `IntegrationTests` | 3 | 通知创建/分页（回填发送者名）/我的通知/未读数/已读/全局通知/全部已读/删除；`UserRegisteredIntegrationEvent` 处理两次仅生成一条欢迎通知且 Inbox 幂等；鉴权与健康检查 |
| Authorization | `IntegrationTests` | 3 | 种子角色/菜单树/我的菜单、内部 access/批量角色/角色列表/数据范围/统计；角色 CRUD（重码 400、分页、角色菜单、数据范围 Custom/非法值 400）、Internal 用户角色分配与移除、菜单 CRUD、令牌版本递增客户端被调用；权限 403/401 与健康检查 |
| Organization | `IntegrationTests` | 2 | 种子部门树、分页、部门 CRUD（重复编码 400）、内部部门目录与统计、删除与 404、健康检查；数据范围仅见本部门、越权查询 404、越权父部门 400、范围内创建成功 |
| Settings | `IntegrationTests` | 2 | 种子字典按编码取项、分页按 type 过滤、字典父子创建/更新/校验错误 400/删除与 404；仪表盘 stats/trend/recent-logs 委托聚合客户端、权限 403/401、健康检查 |
| Audit | `UnitTests` | 3 | 审计实体默认值、`AssignId`、分页请求默认值 |
| Audit | `IntegrationTests` | 4 | 审计事件经 Handler 重复投递仅落库一次、管理员按关键字分页、非全局用户仅见自己范围日志、无权限 403；`clear?before=` 仅删除早于截止时间的日志；仪表盘 summary/trend/recent-logs 基于自建数据断言；鉴权与健康检查 |
| Files | `UnitTests` | 3 | `FileService` 上传合法 PNG → 下载字节/类型/文件名一致 → 列表关键字过滤 → 删除（重复删除抛 `NotFoundException`）；非法扩展名/签名不匹配/文本含 NUL/空文件/超过 10MB 拒绝；文本与 PDF 上传及分页 |
| Files | `IntegrationTests` | 3 | 上传（multipart）→ 列表 `{items,total}` → 详情 → 下载原始流 → `/uploads/{storedName}` 认证/签名访问与 `X-Content-Type-Options: nosniff` → 删除后 404；非法扩展名/签名不匹配 400 与权限 403；鉴权与健康检查 |

## 2. 集成测试约定

- 基类：`WebApplicationFactory<Program>`，`ConfigureWebHost` 中：
  - `UseEnvironment("Development")`；
  - `ConfigureAppConfiguration` 使用 `AddInMemoryCollection` 覆盖 `ConnectionStrings:DefaultConnection`（临时 SQLite 文件）、`Jwt:*`（测试 Issuer/Audience/Secret）、`Messaging:Provider=InMemory`、`Messaging:Outbox:PollIntervalSeconds=3600`（避免后台 Outbox 干扰）、服务特有配置（如 `Storage:UploadsPath` 临时目录、`AppSettings:Captcha:Enabled=false`）。
  - `ConfigureServices` 中用 `services.RemoveAll<IXxxClient>()` + `AddSingleton(Fake)` 替换所有跨服务 HTTP 端口接口（Identity 的 Authorization/Organization 客户端、Authorization 的 Identity/Organization 客户端、Organization 的 Identity/Authorization、Settings 的 `IDashboardClient`、Notification 的 `IIdentityUserClient`、Audit 的 Identity/Authorization、Audit 的客户端）。
- 临时资源在 `Dispose` 中清理数据库文件（含 `-wal`/`-shm`）与上传目录。
- 手动构造测试 JWT（HS256，Claims：`sub`、`email`、`name`、`role`、`permission`）；`RequirePermission` 既接受 `admin` 角色也接受匹配的 `permission` 声明。
- 响应使用 `JsonSerializerOptions(JsonSerializerDefaults.Web)` 反序列化 `ApiResponse<T>` / `PaginatedResponse<T>`。
- 数据隔离：Notification 在测试开始清空通知与接收人表；Audit 仪表盘测试清空并写入固定数据；Organization 测试结束删除创建的部门，保证用例与执行顺序无关。
- 事件幂等测试直接解析用例服务（`NotificationService.HandleUserRegisteredAsync` / `AuditLogService.HandleRecordedAsync`）调用两次，避免 InMemory 总线在宿主启动时的订阅时序问题。
- 注意：Identity 的 `OnlineUserService` 使用静态内存字典，测试中避免强制下线管理员等共享账号。

## 3. 冒烟测试

`tools/verify-stack.ps1`：构建 → 测试 → 启动七服务 + 网关（临时 SQLite/上传目录）→ 经网关完成登录、资料、权限码、用户分页、角色、菜单、部门、字典、仪表盘、通知、审计、文件（含 `curl.exe` 上传/下载/删除）检查 → 清理进程与临时文件。

## 4. CI

`.github/workflows/ci.yml`：

- `backend`：`dotnet restore/build/test` 根解决方案 + 漏洞扫描。
- `backend-docker`：构建 7 个服务与网关镜像。
- `frontend`：`pnpm install --frozen-lockfile` + `pnpm run build:antd`。
