# API 参考

所有外部调用统一经网关（本地 `http://localhost:5100`，Compose `http://localhost:8080`）进入；服务直连端口仅用于本地调试、Swagger 与容器健康检查。网关按 `/api/v1` 路径前缀转发到对应服务，响应契约与 `apps/admin-web` 管理端一致。

## 1. 通用约定

### 响应包装

成功与非业务异常统一返回：

```json
{
  "statusCode": 200,
  "success": true,
  "message": "Users retrieved successfully",
  "timestamp": "2026-12-31T07:00:00+00:00",
  "data": {}
}
```

- 分页响应 `data` 为 `{ "items": [...], "metadata": { "pageNumber": 1, "pageSize": 20, "totalCount": 2, "totalPages": 1, "hasPreviousPage": false, "hasNextPage": false } }`。
- 校验错误（HTTP 400）：`{ "statusCode": 400, "success": false, "message": "Validation failed", "timestamp": "...", "errors": { "Email": ["请输入有效的邮箱地址"] } }`。
- 业务异常：HTTP 状态码与 `statusCode` 一致（400/401/403/404/409/500），`success=false`，`message` 为错误信息。
- 登录接口特殊约定：凭证错误、验证码错误、账号锁定均返回 HTTP 200 + `success=false`、`statusCode=400`、`message`（如“邮箱或密码错误”“验证码错误或已过期”）；同一 IP 短时间内失败次数过多时返回 `statusCode=429`（“登录尝试过于频繁，请稍后再试”）。
- 时间字段为 UTC ISO-8601；字段 camelCase。
- `Content-Disposition` 下载与上传文件流 `/uploads/*` 不包 `ApiResponse`。

### 认证与令牌

- 除 `/api/v1/auth/captcha`、`/api/v1/auth/login`、`/api/v1/auth/refresh-token` 与各服务 `/health/*` 外，其余端点需要 `Authorization: Bearer <accessToken>`。
- JWT（HS256）Claims：`sub`（用户 Id）、`email`、`jti`、`name`（`ClaimTypes.Name`）、`token_version`、`must_change_password`、`role`（每个角色编码，`ClaimTypes.Role`）、`permission`（每个权限码）。
- 访问令牌默认 30 分钟；刷新令牌默认 7 天、随机 32 字节 Base64，服务端仅存 SHA-256 摘要，刷新即轮换并使旧刷新令牌失效。
- Identity 每次请求校验用户存在、`token_version` 与强制下线黑名单；其他服务独立验签并信任令牌声明（含 `must_change_password`）。
- 强制改密：`must_change_password=true`（或 Identity 数据库标记）时仅放行 `/auth/change-password`、`/auth/force-change-password`、`/auth/logout`、`/auth/user-info`、`/auth/profile`、`/auth/captcha`，其余返回 403。
- 权限：需要权限码的接口使用 `admin` 角色或匹配的 `permission` 声明；否则 403。未认证返回 401 + `ApiResponse`。

### 链路与网关

- 请求头 `X-Correlation-Id` 可透传，网关与各服务生成/回写并写入日志与 Outbox。
- 网关限流默认 300 次/60 秒/IP，超限 429；CORS 默认允许 `http://localhost:5666`、`http://localhost:5173`。
- 权限码清单：`dashboard:view`；`system:user:list|create|update|delete`；`system:role:list|create|update|delete`；`system:menu:list|create|update|delete`；`system:dept:list|create|update|delete`；`system:dict:list|create|update|delete`；`system:audit:list|clear`；`system:notification:create|list|delete`；`system:file:list|upload|delete`；`system:online:list|force-offline`。

## 2. 健康检查

| 位置 | 端点 | 响应 |
| --- | --- | --- |
| Gateway | `GET /health` | 纯文本 `Healthy` |
| 每个服务 | `GET /health/live` | `{"status":"Healthy","checks":{}}`（进程存活） |
| 每个服务 | `GET /health/ready` | `{"status":"Healthy","checks":{"database":"Healthy"}}`（含数据库） |
| 每个服务 | `GET /swagger`（Development） | Swagger UI |

## 3. 网关路由总览

| 路径前缀 | 服务 | 直连端口 |
| --- | --- | --- |
| `/api/v1/auth/**`、`/api/v1/users/**`、`/api/v1/onlineusers/**` | Identity | 5101 |
| `/api/v1/roles/**`、`/api/v1/menus/**` | Authorization | 5103 |
| `/api/v1/departments/**` | Organization | 5104 |
| `/api/v1/dictionaries/**`、`/api/v1/dashboard/**` | Settings | 5105 |
| `/api/v1/notifications/**` | Notification | 5102 |
| `/api/v1/auditlogs/**` | Audit | 5106 |
| `/api/v1/files/**`、`/uploads/**` | Files | 5107 |

## 4. Identity Service

### 认证（`/api/v1/auth`）

| 方法与路径 | 权限 | 说明 |
| --- | --- | --- |
| `GET /captcha` | 匿名 | 返回 `{ id, svg }`（内嵌 PNG 位图的 SVG data-URI，5 分钟一次性） |
| `POST /login` | 匿名 | 请求 `{ email, password, captchaId?, captchaCode? }`。验证码开启时必须提供；失败计数达阈值（默认 5）锁定 15 分钟；同一 IP 连续失败会触发登录限流（`statusCode=429`）；成功返回 `{ accessToken, refreshToken, requireCaptcha, lockedUntil, mustChangePassword }`；失败返回 HTTP 200 + `success=false`、`statusCode=400` |
| `POST /refresh-token` | 匿名 | 请求 `{ accessToken, refreshToken }`（accessToken 可过期）→ 返回 `{ accessToken, refreshToken }`；无效/过期返回 401 |
| `POST /logout` | 已登录 | 清空刷新令牌、`token_version++`、标记离线 |
| `GET /user-info` | 已登录 | 返回 `{ id, name, email, departmentId, avatar, roles: string[], permissions: string[] }` |
| `GET /codes` | 已登录 | 返回权限码数组 `string[]` |
| `GET /profile` | 已登录 | 返回 `UserDto`（含 `departmentName`、`roles: [{ id, name }]`） |
| `PUT /profile` | 已登录 | 请求 `{ name?, avatar? }` |
| `PUT /change-password` | 已登录 | 请求 `{ oldPassword, newPassword }`；成功后 `token_version++` 使旧令牌失效 |
| `PUT /force-change-password` | 已登录 | 强制改密场景同样请求 `{ oldPassword, newPassword }`，成功后清除 `mustChangePassword` |

### 用户管理（`/api/v1/users`）

| 方法与路径 | 权限 | 说明 |
| --- | --- | --- |
| `GET /` | `system:user:list` | 当前数据范围内的全部用户（`UserDto` 列表） |
| `GET /paged?pageNumber&pageSize&keyword` | `system:user:list` | 分页用户，`keyword` 匹配姓名/邮箱 |
| `GET /{id}` | `system:user:list` | 用户详情（超出数据范围返回 404） |
| `POST /` | `system:user:create` | 请求 `{ name, email, password, departmentId?, roleIds? }` → HTTP 201 用户；新用户 `mustChangePassword=true` 并写入 `UserRegisteredIntegrationEvent` Outbox |
| `PUT /{id}` | `system:user:update` | 请求 `{ name?, email?, password?, departmentId?, roleIds? }`；修改密码标记强制改密并使令牌失效 |
| `DELETE /{id}` | `system:user:delete` | 禁止删除当前登录用户；同时请求 Authorization 清理用户角色 |
| `POST /{id}/roles` | `system:user:update` | 请求体 `[roleId, ...]`，重置用户角色并使令牌失效 |
| `POST /{id}/unlock` | `system:user:update` | 清除登录失败计数与锁定时间 |

`UserDto`：`{ id, name, email, avatar, departmentId, departmentName, roles: [{ id, name }], createdAt, updatedAt }`。

### 在线用户（`/api/v1/onlineusers`）

| 方法与路径 | 权限 | 说明 |
| --- | --- | --- |
| `GET /` | `system:online:list` | 在线用户列表 `{ userId, userName, clientIp, loginTime, lastActiveTime }`（30 分钟无活动自动过期） |
| `DELETE /{userId}` | `system:online:force-offline` | 强制下线（加入内存黑名单并递增 `token_version`、清空刷新令牌） |

## 5. Authorization Service

### 角色（`/api/v1/roles`）

| 方法与路径 | 权限 | 说明 |
| --- | --- | --- |
| `GET /` | `system:role:list` | 全部角色 `RoleDto[]` |
| `GET /paged?pageNumber&pageSize&keyword` | `system:role:list` | 分页（keyword 匹配编码/名称） |
| `GET /{id}` | `system:role:list` | 角色详情 |
| `POST /` | `system:role:create` | 请求 `{ code, name, description?, sort, isEnabled }`；编码重复 400；初始数据权限 `Self`；HTTP 201 |
| `PUT /{id}` | `system:role:update` | 请求 `{ code?, name?, description?, sort?, isEnabled?, dataScope? }`；数据范围变更/禁用/改码会使角色用户令牌失效 |
| `DELETE /{id}` | `system:role:delete` | 删除角色及其菜单/数据范围/用户关联并使相关用户令牌失效 |
| `GET /{id}/menus` | `system:role:list` | 角色已分配菜单列表 |
| `POST /{id}/menus` | `system:role:update` | 请求体 `[menuId, ...]` 重置角色菜单并使相关用户令牌失效 |
| `PUT /{id}/data-scope` | `system:role:update` | 请求 `{ dataScope, customDeptIds? }`；合法值 `All/Self/Dept/DeptAndChild/Custom`，`Custom` 至少一个部门 |

`RoleDto`：`{ id, code, name, description, sort, isEnabled, dataScope, customDeptIds, createdAt }`。

### 菜单（`/api/v1/menus`）

| 方法与路径 | 权限 | 说明 |
| --- | --- | --- |
| `GET /` | `system:menu:list` | 全部菜单 |
| `GET /tree` | `system:menu:list` | 完整菜单树（`MenuTreeDto` 含 `children`） |
| `GET /my-tree` | 已登录 | 当前用户角色对应菜单树（C 端菜单初始化） |
| `GET /paged?pageNumber&pageSize&keyword` | `system:menu:list` | 分页菜单 |
| `GET /{id}` | `system:menu:list` | 菜单详情 |
| `POST /` | `system:menu:create` | 请求 `{ name, path, component?, redirect?, icon?, parentId, type, sort, isEnabled, isExternal, isCache, isVisible, permission?, description? }`；`type`：`Directory`/`Menu`/`Button` |
| `PUT /{id}` | `system:menu:update` | 更新菜单字段 |
| `DELETE /{id}` | `system:menu:delete` | 删除菜单及其角色关联并使相关用户令牌失效 |

## 6. Organization Service

部门（`/api/v1/departments`）：

| 方法与路径 | 权限 | 说明 |
| --- | --- | --- |
| `GET /` | `system:dept:list` | 当前数据范围内的部门列表 |
| `GET /tree` | `system:dept:list` | 数据范围内部门树（`DepartmentTreeDto` 含 `children`） |
| `GET /paged?pageNumber&pageSize&keyword` | `system:dept:list` | 分页（keyword 匹配编码/名称/负责人） |
| `GET /{id}` | `system:dept:list` | 部门详情（超出范围 404） |
| `POST /` | `system:dept:create` | 请求 `{ name, code, leader?, phone?, email?, parentId, sort, isEnabled }`；编码重复 400；父部门超出范围 400；HTTP 201 |
| `PUT /{id}` | `system:dept:update` | 更新部门（编码重复/越权父部门校验） |
| `DELETE /{id}` | `system:dept:delete` | 存在子部门时 400；否则删除 |

`DepartmentDto`：`{ id, name, code, leader, phone, email, parentId, sort, isEnabled, createdAt }`。

## 7. Settings Service

### 字典（`/api/v1/dictionaries`）

| 方法与路径 | 权限 | 说明 |
| --- | --- | --- |
| `GET /` | `system:dict:list` | 全部字典（按创建时间倒序） |
| `GET /paged?pageNumber&pageSize&keyword&dictType` | `system:dict:list` | 分页；`dictType` 精确过滤，`keyword` 模糊匹配类型/名称/标签/值 |
| `GET /type/{dictType}` | `system:dict:list` | 按字典类型查询全部项（按 `sort` 升序） |
| `GET /code/{code}` | `system:dict:list` | 按类型编码返回启用子项 `[{ value, label }]` |
| `GET /{id}` | `system:dict:list` | 字典详情 |
| `POST /` | `system:dict:create` | 请求 `{ dictType, name, value, label, sort, isEnabled, remark?, parentId }`（父项 `parentId=0`，子项挂父项 Id） |
| `PUT /{id}` | `system:dict:update` | 更新字典 |
| `DELETE /{id}` | `system:dict:delete` | 删除字典 |

### 仪表盘（`/api/v1/dashboard`）

| 方法与路径 | 权限 | 说明 |
| --- | --- | --- |
| `GET /stats` | `dashboard:view` | 返回 `{ userCount, roleCount, menuCount, departmentCount, todayLoginCount, activeUserCount }`（聚合 Identity/Authorization/Organization/Audit 内部接口） |
| `GET /trend?days=7` | `dashboard:view` | 返回 `{ items: [{ date: "MM-dd", registerCount, loginCount }] }`（`days` 限制 1–90） |
| `GET /recent-logs?count=10` | `dashboard:view` | 返回 `[{ id, userName, action, module, description, operatedAt }]`（`count` 限制 1–100） |

## 8. Notification Service

基础路径：`/api/v1/notifications`。

| 方法与路径 | 权限 | 说明 |
| --- | --- | --- |
| `POST /` | `system:notification:create` | 请求 `{ title, content, type?, priority?, isGlobal, recipientUserIds? }`；`type` 默认 `Notification`、`priority` 默认 `Normal`；非全局时按 `recipientUserIds` 建接收人记录；返回 `NotificationDto`（`statusCode=201`，HTTP 200） |
| `GET /paged?pageNumber&pageSize&keyword` | `system:notification:list` | 全部分页（回填 `senderName`） |
| `GET /my?pageNumber&pageSize&keyword` | 已登录 | 当前用户可见通知（全局通知 + 指定接收人通知），含 `isRead` |
| `GET /unread-count` | 已登录 | 返回 `{ count }` |
| `PUT /{id}/read` | 已登录 | 标记指定通知已读（必要时补建接收人记录） |
| `PUT /read-all` | 已登录 | 当前用户全部通知标记已读（含全局通知） |
| `DELETE /{id}` | `system:notification:delete` | 删除通知及接收人记录 |

`NotificationDto`：`{ id, title, content, type, priority, senderId, senderName, isGlobal, isRead, createdAt }`。

## 9. Audit Service

操作日志（`/api/v1/auditlogs`）：

| 方法与路径 | 权限 | 说明 |
| --- | --- | --- |
| `GET /paged?pageNumber&pageSize&keyword&userId&module&action&startTime&endTime` | `system:audit:list` | 按当前用户数据范围过滤（非全局范围仅见自己与可见部门用户日志）；按 `operatedAt` 倒序；`keyword` 匹配用户名/描述/请求路径 |
| `DELETE /clear?before=ISO8601` | `system:audit:clear` | 删除 `operatedAt < before` 的日志 |

`AuditLogDto`：`{ id, userId, userName, action, module, description, targetId, httpMethod, requestPath, requestData, statusCode, clientIp, userAgent, duration, operatedAt }`。

## 10. Files Service

| 方法与路径 | 权限 | 说明 |
| --- | --- | --- |
| `GET /api/v1/files?pageNumber&pageSize&keyword` | `system:file:list` | `data` 为 `{ items: FileDto[], total }`（注意此接口为 `{ items, total }`，与前端 `getFileListApi` 一致）；`keyword` 匹配文件名 |
| `POST /api/v1/files/upload` | `system:file:upload` | `multipart/form-data` 字段 `file`；单文件 ≤10MB；扩展名白名单 jpg/jpeg/png/gif/bmp/pdf/doc/xls/ppt/docx/xlsx/pptx/txt/zip/rar；校验文件头魔数（txt 不允许 NUL 字节）；存储名 `{guid}{ext}`；返回上传后的 `FileDto` |
| `GET /api/v1/files/{id}` | `system:file:list` | 文件元数据；不存在 404 |
| `GET /api/v1/files/file-url?path=uploads/{storedName}` | 已登录 | 返回 `{ fileUrl }`，为静态路径生成带 `expires+sig` 的 HMAC 签名访问 URL（有效期见 `Storage:DownloadUrlTtlMinutes`） |
| `GET /api/v1/files/{id}/download` | `system:file:list` | 返回原始文件流（`Content-Type` 由服务端按扩展名推导，下载文件名为原始文件名） |
| `DELETE /api/v1/files/{id}` | `system:file:delete` | 删除物理文件与元数据 |
| `GET /uploads/{storedName}` | 已登录或有效签名 | 静态访问上传文件；未携带认证信息时须提供有效 `expires`、`sig` 查询参数，否则 401；响应带 `X-Content-Type-Options: nosniff` |

`FileDto`：`{ id, fileName, filePath, fileUrl, contentType, fileSize, uploaderId, createdAt }`；`filePath` 为不带签名的静态路径（形如 `uploads/{storedName}`），`fileUrl` 为带签名与过期时间的访问 URL（用于 `<img>` 等无法携带 `Authorization` 头的场景）。上传错误（非白名单、签名不匹配、空文件、超过 10MB）返回 HTTP 400 + `ApiResponse.Error`。

## 11. 内部接口（不经网关，仅服务间调用）

所有 `/internal/*` 端点均为服务间调用，不配置网关路由；调用方必须携带与 `Internal:SharedToken` 一致的 `X-Internal-Token` 请求头（Development 未配置时放行，Production 未配置时一律拒绝）。

| 服务 | 端点 | 返回 |
| --- | --- | --- |
| Identity | `GET /internal/users/{id}/basic` | `UserBasicDto { id, name, email, avatar, departmentId }`；不存在 404 |
| Identity | `GET /internal/users/count` | `{ userCount }` |
| Identity | `POST /internal/users/ids-by-filter` | 请求 `{ currentUserId, departmentIds, includeSelf }` → `int[]` |
| Identity | `POST /internal/users/token-version/bump` | 请求 `{ userIds?, all }` → 204 |
| Authorization | `GET /internal/users/{id}/access` | `{ roles: string[], permissions: string[] }` |
| Authorization | `POST /internal/users/roles/batch` | 请求 `[userId, ...]` → `[{ userId, roles: [{ id, code, name }] }]` |
| Authorization | `GET /internal/roles` | `[{ id, code, name }]` |
| Authorization | `PUT /internal/users/{id}/roles` | 请求 `{ roleIds: [...] }` → 204 |
| Authorization | `DELETE /internal/users/{id}/roles` | 204 |
| Authorization | `GET /internal/users/{id}/data-scope?departmentId=` | `{ isAll, includeSelf, departmentIds }` |
| Authorization | `GET /internal/stats` | `{ roleCount, menuCount }` |
| Organization | `GET /internal/departments` | `[{ id, parentId, name, code, isEnabled }]` |
| Organization | `GET /internal/departments/count` | `{ departmentCount }` |
| Audit | `GET /internal/audit/dashboard/summary` | `{ todayLoginCount, activeUserCount }` |
| Audit | `GET /internal/audit/dashboard/trend?days=7` | `{ items: [{ date, registerCount, loginCount }] }` |
| Audit | `GET /internal/audit/dashboard/recent-logs?count=10` | `[{ id, userName, action, module, description, operatedAt }]` |

## 12. 前端接入说明

- 前端基础路径为 `VITE_GLOB_API_URL=/api/v1`；`apps/admin-web/apps/web-antd/vite.config.ts` 将 `/api` 与 `/uploads` 代理到网关 `http://localhost:5100`。
- 前端接口路径（`/auth/*`、`/users/*`、`/roles/*`、`/menus/*`、`/departments/*`、`/dictionaries/*`、`/dashboard/*`、`/notifications/*`、`/auditlogs/*`、`/files/*`、`/onlineusers/*`）全部由网关按前缀转发到对应服务。
- 请求封装 `src/api/request.ts` 依赖 `{ success, data }` 包装与分页 `result.items / result.metadata.totalCount`，与后端响应契约一致。
- 若前端新增接口调用，只需对应服务的控制器实际存在该路由（同一 `/api/v1/<controller>` 前缀内网关无需改动）。
