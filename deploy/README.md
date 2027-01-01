# Deployment boundary

当前部署单元：

- `apps/gateway`：YARP API 网关（统一入口，默认容器端口 8080，统一 `/api/v1` 路由前缀）
- `services/identity`：Identity 服务（独立 SQLite 数据卷 `identity-data`）
- `services/notification`：Notification 服务（独立 SQLite 数据卷 `notification-data`）
- `services/authorization`：Authorization 服务（独立 SQLite 数据卷 `authorization-data`）
- `services/organization`：Organization 服务（独立 SQLite 数据卷 `organization-data`）
- `services/settings`：Settings 服务（独立 SQLite 数据卷 `settings-data`）
- `services/audit`：Audit 服务（独立 SQLite 数据卷 `audit-data`）
- `services/files`：Files 服务（独立 SQLite + 上传目录，数据卷 `files-data`）
- RabbitMQ：跨服务事件总线（topic exchange `chet.events` + 死信 `chet.events.dlx`，管理台 15672）

编排入口为仓库根目录 `docker-compose.yml`，环境变量模板为 `.env.example`。完整的镜像构建、网络与数据卷、迁移、发布检查清单与回滚策略见 [部署指南](../docs/operations/deployment.md)。

部署文件只描述运行边界，不保存业务代码和真实密钥；生产环境的连接字符串、JWT 密钥、消息队列地址、服务间地址与 CORS 来源通过密钥管理系统或环境变量注入。

> 前端 `apps/admin-web` 为仓库内置的独立工作区，通过网关访问后端，开发代理指向 `http://localhost:5100`；接口契约见 [API 参考](../docs/reference/api.md#前端接入说明)。
