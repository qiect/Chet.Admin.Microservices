# API 网关

网关位于 `apps/gateway/src/Chet.Admin.Gateway`，基于 **YARP Reverse Proxy 2.3**，是外部流量进入微服务群的统一入口。

## 1. 职责边界

网关负责：

- 按路径前缀进行反向代理与集群地址配置
- 浏览器跨域（CORS）策略
- 基于客户端 IP 的固定窗口限流
- 生成/透传 `X-Correlation-Id`，并写回响应头
- 请求日志（Serilog）与 `/health` 健康检查
- 将 `Authorization` 等请求头原样转发给上游服务

网关**不负责**：业务逻辑与数据访问、JWT 签发与验签、服务发现（当前使用静态集群地址）。

## 2. 路由与集群

网关按统一的 `/api/v1` 路径前缀路由，管理端 `apps/admin-web` 只需将请求代理指向网关即可访问全部后端能力：

| Route | 匹配路径 | Cluster | 默认上游（本地） | Docker Compose 上游 |
| --- | --- | --- | --- | --- |
| `identity-auth` | `/api/v1/auth/{**catch-all}` | `identity` | `http://localhost:5101/` | `http://identity:8080/` |
| `identity-users` | `/api/v1/users/{**catch-all}` | `identity` | `http://localhost:5101/` | `http://identity:8080/` |
| `identity-onlineusers` | `/api/v1/onlineusers/{**catch-all}` | `identity` | `http://localhost:5101/` | `http://identity:8080/` |
| `authorization-roles` | `/api/v1/roles/{**catch-all}` | `authorization` | `http://localhost:5103/` | `http://authorization:8080/` |
| `authorization-menus` | `/api/v1/menus/{**catch-all}` | `authorization` | `http://localhost:5103/` | `http://authorization:8080/` |
| `organization-departments` | `/api/v1/departments/{**catch-all}` | `organization` | `http://localhost:5104/` | `http://organization:8080/` |
| `settings-dictionaries` | `/api/v1/dictionaries/{**catch-all}` | `settings` | `http://localhost:5105/` | `http://settings:8080/` |
| `settings-dashboard` | `/api/v1/dashboard/{**catch-all}` | `settings` | `http://localhost:5105/` | `http://settings:8080/` |
| `notification` | `/api/v1/notifications/{**catch-all}` | `notification` | `http://localhost:5102/` | `http://notification:8080/` |
| `audit` | `/api/v1/auditlogs/{**catch-all}` | `audit` | `http://localhost:5106/` | `http://audit:8080/` |
| `files-api` | `/api/v1/files/{**catch-all}` | `files` | `http://localhost:5107/` | `http://files:8080/` |
| `files-static` | `/uploads/{**catch-all}` | `files` | `http://localhost:5107/` | `http://files:8080/` |

- 路径原样转发，不做前缀重写：例如 `/api/v1/auth/login` 转发到 Identity 后仍是 `/api/v1/auth/login`，与服务控制器 `[Route("api/v{version:apiVersion}/[controller]")]` 一致（路由大小写不敏感）。
- 各服务的 `/internal/*` 内部接口**不配置路由**，外部无法经网关访问。
- 网关自身健康检查：`GET /health`（仅表示网关进程存活，不探测上游）。
- 上游不可用时由 YARP 返回 502/504；服务健康通过各服务 `/health/live`、`/health/ready` 与编排健康检查观测。

新增路由：在 `ReverseProxy.Routes` 增加 Route（`ClusterId` + `Match.Path`），在 `ReverseProxy.Clusters` 增加目标地址；Compose 中通过环境变量覆盖上游地址：

```yaml
environment:
  - ReverseProxy__Clusters__identity__Destinations__primary__Address=http://identity:8080/
```

## 3. 中间件管道

`Program.cs` 顺序：

1. `UseForwardedHeaders()`：还原反向代理/负载均衡后的真实客户端 IP（限流与审计按真实来源识别）。
2. `UseSerilogRequestLogging()`：结构化请求日志（`Service=gateway`、`Environment`）。
3. correlationId 中间件：读取/生成 `X-Correlation-Id`，写回请求头（供 YARP 转发）与响应头。
4. `UseCors()`：默认策略。
5. `UseRateLimiter()`：全局固定窗口限流。
6. `MapHealthChecks("/health")` 与 `MapReverseProxy()`。

## 4. CORS

`Cors:AllowedOrigins` 为数组：

- 为空：允许任意来源、方法和请求头（仅建议本地开发）。
- 非空：仅允许列表中的来源（`WithOrigins(...).AllowAnyHeader().AllowAnyMethod()`）。

默认：`http://localhost:5666`（前端 Vite 开发端口）、`http://localhost:5173`。Compose 通过 `Cors__AllowedOrigins__0` 覆盖。生产环境应显式配置真实前端域名并启用 HTTPS。

## 5. 限流

```json
"RateLimiting": { "PermitLimit": 300, "WindowSeconds": 60 }
```

- 分区键：客户端连接 IP；固定窗口，`QueueLimit = 0`，超限返回 `429 Too Many Requests`。
- 已启用 `ForwardedHeaders` 还原代理后的真实客户端 IP；默认信任任意代理，生产环境应在网关配置 `KnownProxies`/`KnownNetworks` 限定为实际入口代理。

## 6. 本地运行与前端代理

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project apps/gateway/src/Chet.Admin.Gateway
```

默认监听 `http://localhost:5100`（`appsettings.json` 的 `Urls`）；Compose 监听容器 `8080`，映射到宿主机 `${GATEWAY_PORT:-8080}`。

前端 `apps/admin-web/apps/web-antd/vite.config.ts` 已将 `/api` 与 `/uploads` 代理到 `http://localhost:5100`，前端接口基础路径为 `/api/v1`。

## 7. 演进建议

- 在网关统一接入认证预校验与基于策略的授权，减少无效流量进入业务服务。
- 增加按服务/租户的令牌桶限流与熔断重试（YARP + Polly）。
- 对接服务发现（Consul / Kubernetes DNS）替换静态地址。
- 聚合各服务 Swagger 文档。
