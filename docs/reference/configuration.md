# 配置参考

配置遵循 ASP.NET Core 约定：`appsettings.json` + 环境变量（`__` 分隔层级）+ 命令行。容器部署时重要配置均通过环境变量注入。

## 1. 各服务通用配置

| 配置项 | 默认值 | 说明 |
| --- | --- | --- |
| `Urls` | 每服务固定端口（见下表） | 本地/测试监听地址；容器内由 `ASPNETCORE_URLS=http://+:8080` 覆盖 |
| `ConnectionStrings:DefaultConnection` | `Data Source=data/<service>.db` | 每服务独立 SQLite 文件；容器为 `/data/<service>.db` |
| `Jwt:Issuer` | `Chet.Admin` | 签发方，所有服务与网关一致 |
| `Jwt:Audience` | `Chet.Admin.Services` | 受众 |
| `Jwt:SecretKey` | 开发占位密钥 | ≥32 字符；**Production 禁止使用 `JwtOptions.DevelopmentSecret`**（启动校验失败） |
| `Jwt:AccessTokenMinutes` | `30` | 访问令牌有效期 |
| `Jwt:RefreshTokenDays` | `7` | 刷新令牌有效期 |
| `Messaging:ServiceName` | 当前服务名 | 消费队列与信封 producer 名（小写） |
| `Messaging:Provider` | `InMemory` | `InMemory` 或 `RabbitMq`（校验） |
| `Messaging:Outbox:PollIntervalSeconds` / `BatchSize` | `2`（模板 appsettings）/ `50` | 必须为正数（校验） |
| `Messaging:RabbitMq:HostName/Port/UserName/Password/VirtualHost` | `localhost/5672/guest/guest//` | `Provider=RabbitMq` 时 `HostName` 必填 |
| `Messaging:RabbitMq:Exchange` / `DeadLetterExchange` | `chet.events` / `chet.events.dlx` | topic exchange 与死信 exchange |
| `Messaging:RabbitMq:PrefetchCount` | `10` | 消费预取数 |

服务端口与默认数据库文件：

| 服务 | `Urls` | 默认数据库 |
| --- | --- | --- |
| gateway | `http://localhost:5100` | — |
| identity | `http://localhost:5101` | `data/identity.db` |
| notification | `http://localhost:5102` | `data/notification.db` |
| authorization | `http://localhost:5103` | `data/authorization.db` |
| organization | `http://localhost:5104` | `data/organization.db` |
| settings | `http://localhost:5105` | `data/settings.db` |
| audit | `http://localhost:5106` | `data/audit.db` |
| files | `http://localhost:5107` | `data/files.db` + `data/uploads/` |

## 2. 服务特有配置

### Identity（`AppSettings` 节点）

```json
"AppSettings": {
  "PasswordPolicy": {
    "ExpirationDays": 90,
    "MinLength": 6,
    "RequireUppercase": false,
    "RequireLowercase": false,
    "RequireDigit": false,
    "RequireSpecialChar": false
  },
  "Captcha": { "Enabled": true },
  "LoginLockout": { "MaxFailCount": 5, "LockMinutes": 15 }
}
```

- `PasswordPolicy`：密码最小长度（至少 6）、字符要求、过期天数（>0 时超过天数的密码登录后要求改密）。
- `Captcha:Enabled`：登录是否校验图形验证码。
- `LoginLockout`：连续失败次数阈值与锁定时长（分钟）。
- `Services:Authorization:BaseUrl`（默认 `http://localhost:5103`）、`Services:Organization:BaseUrl`（默认 `http://localhost:5104`）——内部接口地址。

### 服务间地址（`Services` 节点）

| 服务 | 配置项 | 本地默认 |
| --- | --- | --- |
| identity | `Services:Authorization:BaseUrl`、`Services:Organization:BaseUrl` | `http://localhost:5103`、`http://localhost:5104` |
| notification | `Services:Identity:BaseUrl` | `http://localhost:5101` |
| authorization | `Services:Identity:BaseUrl`、`Services:Organization:BaseUrl` | `http://localhost:5101`、`http://localhost:5104` |
| organization | `Services:Identity:BaseUrl`、`Services:Authorization:BaseUrl` | `http://localhost:5101`、`http://localhost:5103` |
| settings | `Services:Identity:BaseUrl`、`Services:Authorization:BaseUrl`、`Services:Organization:BaseUrl`、`Services:Audit:BaseUrl` | 5101 / 5103 / 5104 / 5106 |
| audit | `Services:Identity:BaseUrl`、`Services:Authorization:BaseUrl` | `http://localhost:5101`、`http://localhost:5103` |

Compose 中对应环境变量如 `Services__Authorization__BaseUrl=http://authorization:8080`。

### 内部接口防护（`Internal` 节点）

| 配置项 | 默认值 | 说明 |
| --- | --- | --- |
| `Internal:SharedToken` | 空 | 服务间内部接口（`/internal/*`）共享令牌，调用方需携带 `X-Internal-Token` 头。为空时 Development 放行（本地联调），**Production 一律拒绝（fail-closed）**；Compose 经 `INTERNAL_SERVICE_TOKEN` 必填注入 |

### Files（`Storage` 节点）

| 配置项 | 默认值 | 说明 |
| --- | --- | --- |
| `Storage:UploadsPath` | `data/uploads` | 上传目录；相对路径基于服务内容根目录解析为绝对路径，目录自动创建；Compose 为 `/data/uploads` |
| `Storage:DownloadUrlTtlMinutes` | `10080`（7 天） | 签名访问 URL（`FileDto.FileUrl`）有效期；`/uploads` 未认证访问必须持有有效 `expires+sig` 签名 |

### Gateway（`apps/gateway`）

| 配置项 | 说明 |
| --- | --- |
| `ReverseProxy:Routes` | 路由表（Route → ClusterId + `Match.Path`），见 [API 网关](../architecture/gateway.md) |
| `ReverseProxy:Clusters` | 集群目标地址（`Destinations.primary.Address`），Compose 通过 `ReverseProxy__Clusters__<cluster>__Destinations__primary__Address` 覆盖 |
| `Cors:AllowedOrigins` | 允许的前端来源数组；为空允许任意来源（仅本地） |
| `RateLimiting:PermitLimit` / `WindowSeconds` | 固定窗口限流（默认 300 次/60 秒/IP） |

## 3. 环境变量映射示例

| 配置 | 环境变量 |
| --- | --- |
| 连接字符串 | `ConnectionStrings__DefaultConnection=Data Source=/data/identity.db` |
| JWT 密钥 | `Jwt__SecretKey=...` |
| 验证码开关 | `AppSettings__Captcha__Enabled=false` |
| 消息队列 | `Messaging__Provider=RabbitMq`、`Messaging__RabbitMq__HostName=rabbitmq`、`Messaging__RabbitMq__UserName=...`、`Messaging__RabbitMq__Password=...` |
| 上传目录 | `Storage__UploadsPath=/data/uploads` |
| 内部令牌 | `Internal__SharedToken=...`（生产必配，见 `.env.example` 的 `INTERNAL_SERVICE_TOKEN`） |
| 内部地址 | `Services__Authorization__BaseUrl=http://authorization:8080` |

## 4. 安全与生产约束

- `Jwt:SecretKey` 至少 32 字符；Production 环境使用默认开发密钥会在启动时校验失败；Compose 通过 `.env` 的 `JWT_SECRET_KEY` 强制提供（缺失时报错）。
- 各服务对 `Jwt`、`Messaging` 配置启用 `ValidateOnStart`，配置错误时进程启动失败而非运行期才发现。
- 内部接口（`/internal/*`）未配置网关路由，不对外暴露；生产环境应通过容器网络/网络策略限制访问来源。
- 生产环境应显式配置 `Cors:AllowedOrigins` 为真实前端域名并启用 HTTPS。
- 刷新令牌仅保存 SHA-256 摘要；密码使用 BCrypt（workFactor 12）；上传文件强制扩展名白名单与文件头魔数校验，静态资源响应带 `nosniff`。
