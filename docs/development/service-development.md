# 服务开发规范

## 1. 目录与命名约定

| 约定 | 值 | 示例 |
| --- | --- | --- |
| 服务目录 | `services/<service>/` | `services/audit/` |
| 解决方案 | `services/<service>/Chet.Admin.<Name>.slnx` | `Chet.Admin.Audit.slnx` |
| 四层项目 | `src/Chet.Admin.<Name>.{Api,Application,Domain,Infrastructure}` | `Chet.Admin.Audit.Application` |
| 测试项目 | `tests/Chet.Admin.<Name>.{UnitTests,IntegrationTests}` | `Chet.Admin.Audit.IntegrationTests` |
| Dockerfile | `services/<service>/Dockerfile` | 多阶段构建，入口 `Chet.Admin.<Name>.Api.dll` |
| 契约项目 | `packages/contracts/src/Chet.Admin.<Name>.Contracts` | `Chet.Admin.Audit.Contracts` |
| 对外路由 | `api/v{version:apiVersion}/[controller]` → `/api/v1/<controller>` | `/api/v1/auditlogs/paged` |
| 内部路由 | `internal/...`（单独控制器，`[AllowAnonymous]`） | `/internal/users/{id}/basic` |
| 数据库文件 | `data/<service>.db`（`ConnectionStrings:DefaultConnection`） | `Data Source=data/audit.db` |

根解决方案 `Chet.Admin.Microservices.slnx` 必须包含所有项目；新增服务时同步更新根解决方案、服务解决方案、`docker-compose.yml`、网关路由、CI Docker 构建与 `tools/verify-stack.ps1`。

## 2. 分层规则

- **Domain**：实体（继承 `Entity<int>`）、枚举/值对象与不变式；仅引用 `Chet.Admin.BuildingBlocks`。需要种子固定主键时提供 `AssignId(int)`。
- **Application**：
  - 用例服务（`XxxService`）构造函数注入 `IXxxDbContext`、`ICurrentUser`、端口接口（HTTP 目录客户端）、`IEventOutbox`、`IInboxGuard`、`ILogger<T>`。
  - `IXxxDbContext : IUnitOfWork` 暴露本服务 `DbSet`；禁止引用其它服务实体。
  - DTO/Contracts、FluentValidation 验证器（`AddValidatorsFromAssemblyContaining` 注册）。
  - 业务失败抛 `BadRequestException` / `NotFoundException` / `ConflictException` / `ForbiddenException` 等，不返回 null 或手工拼错误响应。
- **Infrastructure**：
  - `XxxDbContext : ChetDbContext, IXxxDbContext`，重写 `OnModelCreatingCore`，提供 `IDesignTimeDbContextFactory<XxxDbContext>`（迁移生成用）。
  - `AddXxxInfrastructure(configuration)`：延迟从 `IConfiguration` 读取连接串（便于测试覆盖）、`AddScoped<IXxxDbContext>`、`AddChetDbContextMapping`、`AddChetMessaging`、`AddHttpClient<IXxxClient, XxxClient>`（地址取 `Services:*:BaseUrl`，超时 15s）、`AddHostedService<XxxConsumer>`（如有事件消费）。
  - 种子数据：`SeedXxxAsync(this IServiceProvider)`，有数据则跳过，固定 Id 以便种子数据与集成测试稳定引用。
- **Api**：控制器只做模型绑定、权限标注与 `ApiResponse` 包装；`Program.cs` 顺序为 `AddChetServiceDefaults<TDbContext>` → 应用/基础设施注册 → `AddChetApi` → `UseChetApi` → `MapChetEndpoints` → `MapControllers` → `ApplyMigrationsAsync` → 种子。

## 3. 接口与契约约定

- 响应统一使用 `ApiResponse` / `ApiResponse<T>`；分页返回 `PaginatedResponse<T>.Ok(items, totalCount, pageNumber, pageSize, message)`（`data.items + data.metadata.totalCount`）。
- 需要权限的接口标注 `[RequirePermission("module:resource:action")]`；权限码清单见 [API 参考](../reference/api.md)。
- 验证失败由 `ValidationFilter` 返回 HTTP 400 `ValidationErrorResponse`（`success=false`、`errors` 字典）。
- 业务异常由 `ExceptionHandlingMiddleware` 输出 `ApiResponse.Error(message, statusCode)`，HTTP 状态码与 `statusCode` 一致（登录失败除外：Identity 登录接口按既有契约返回 HTTP 200 + `success=false`、`statusCode=400`）。
- 内部接口返回原始 DTO/列表（不包 `ApiResponse`），由 `HttpClient` 的 `ReadFromJsonAsync<T>` 直接消费；内部控制器不加 `[Authorize]`，由 `InternalServiceAuthMiddleware` 校验 `X-Internal-Token`，且不进网关路由。
- 需要数据权限的查询：调用 Identity `internal/users/{id}/basic` 取得当前用户部门 → Authorization `internal/users/{id}/data-scope?departmentId=` 解析范围 → 必要时调用 Identity `internal/users/ids-by-filter` 获取允许的用户 ID 集合。

## 4. 写操作审计

无需在每个接口手动记录审计：`AuditLogMiddleware` 自动捕获已认证用户对 `/api/v*` 的写操作并经 Outbox 发布 `AuditLogRecordedIntegrationEvent`。特殊操作（如登录）在用例中手动 `EnqueueAsync` 审计事件并随事务提交。

## 5. EF Core 迁移

已安装 `dotnet-ef` 后，在服务 Infrastructure 项目生成/更新迁移（`--no-build` 可选，需先构建）：

```bash
dotnet ef migrations add InitialCreate \
  --project services/audit/src/Chet.Admin.Audit.Infrastructure/Chet.Admin.Audit.Infrastructure.csproj \
  --startup-project services/audit/src/Chet.Admin.Audit.Api/Chet.Admin.Audit.Api.csproj \
  --context AuditDbContext \
  --output-dir Persistence/Migrations
```

- 每个服务的模型变更必须新增独立迁移，不修改已提交的历史迁移（开发期重建初始迁移时需先删除旧 `Migrations` 目录并重新构建，避免旧迁移类型残留在 bin 中）。
- 启动时 `ApplyMigrationsAsync<TDbContext>()` 自动应用迁移并创建 SQLite 目录。
- 测试使用临时 SQLite 文件，迁移与种子在 `WebApplicationFactory` 启动时实际执行。

## 6. 新增事件 / 消费者

1. 在 `packages/contracts/src/Chet.Admin.<Name>.Contracts` 新增 `IntegrationEvent` 派生记录。
2. 发布方注入 `IEventOutbox`，在业务保存前 `EnqueueAsync`。
3. 消费方新增 `BackgroundService`（连接失败每 5 秒重试调用 `IEventBus.SubscribeAsync<TEvent>`），在用例中注入 `IInboxGuard` 做幂等并保存 Inbox 记录。

## 7. 新增服务步骤（清单）

1. 创建 `services/<svc>/src/Chet.Admin.<Name>.{Domain,Application,Infrastructure,Api}` 与 `.slnx`、`Dockerfile`（参考 `services/authorization/Dockerfile`：复制 `Directory.*`、`global.json`、`packages/building-blocks`、`packages/contracts`、`services/<svc>`）。
2. `Program.cs`：端口写入 `appsettings.json`（5100 段避免冲突，现有：gateway 5100、identity 5101、notification 5102、authorization 5103、organization 5104、settings 5105、audit 5106、files 5107）。
3. 生成迁移；如需测试，添加 `UnitTests`/`IntegrationTests`（外部 HTTP 端口用 Fake 替换，临时 SQLite 与临时目录清理）。
4. 更新：根 `Chet.Admin.Microservices.slnx`、网关 `appsettings.json`（Routes/Clusters）、`docker-compose.yml`（服务、卷、环境变量、网关 `depends_on`）、`.github/workflows/ci.yml`（Docker 构建）、`tools/verify-stack.ps1`（启动与冒烟）。
5. 更新文档：`README.md`、`docs/reference/api.md`、`docs/reference/configuration.md`、`docs/architecture/*`。
