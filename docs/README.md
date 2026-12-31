# 文档中心

本目录是 `Chet.Admin` 微服务模板框架的官方文档，按 **架构 / 开发 / 参考 / 运维** 四类组织，内容与 `feat/microservices-template` 分支代码保持同步；修改架构、配置或接口时应同步更新对应文档。

## 文档导航

### 架构（Architecture）

| 文档 | 内容 |
| --- | --- |
| [架构总览](./architecture/overview.md) | 七个服务的边界、数据所有权、同步/异步协作、目录结构与请求流程 |
| [共享构建块](./architecture/building-blocks.md) | BuildingBlocks 四个包的职责、统一响应、权限、改密与审计中间件、Outbox/Inbox |
| [事件驱动与消息](./architecture/messaging.md) | 集成事件契约、Outbox/Inbox、RabbitMQ 拓扑、幂等与死信 |
| [API 网关](./architecture/gateway.md) | YARP 路由表、CORS、限流、correlationId 与服务地址配置 |

### 开发（Development）

| 文档 | 内容 |
| --- | --- |
| [快速开始](./development/getting-started.md) | 环境要求、构建测试、本地启动七服务、Compose、冒烟脚本、前端开发 |
| [服务开发规范](./development/service-development.md) | 分层约定、旧契约兼容、DI 组合、EF Core 迁移、新增接口/事件/服务步骤 |
| [测试指南](./development/testing.md) | 单元测试、集成测试（外部端口 Fake）、隔离策略、运行与 CI |

### 参考（Reference）

| 文档 | 内容 |
| --- | --- |
| [API 参考](./reference/api.md) | 全部对外端点、权限码、统一响应与分页、内部接口、种子数据、前端接入 |
| [配置参考](./reference/configuration.md) | 各服务配置项、环境变量映射、Production 安全约束 |

### 运维（Operations）

| 文档 | 内容 |
| --- | --- |
| [部署指南](./operations/deployment.md) | 镜像、Compose 编排（7 服务 + RabbitMQ + 网关）、数据卷、迁移与发布清单 |
| [可观测性与排错](./operations/observability.md) | 日志与 correlationId、健康检查、Outbox/Inbox/死信排查、常见问题 |

## 推荐阅读路径

- **首次接触**：架构总览 → 快速开始 → API 参考
- **开发新功能**：服务开发规范 → API 参考 → 测试指南
- **新增微服务**：服务开发规范“新增服务步骤” → API 网关 → 配置参考
- **上线与排障**：部署指南 → 可观测性与排错

## 目录约定

```text
docs/
├── README.md
├── architecture/   # 架构决策、服务边界与共享能力
├── development/    # 开发流程、规范与测试
├── reference/      # 配置与接口清单
└── operations/     # 部署、运维与可观测性
```

> `apps/admin-web` 作为独立前端工作区保留，其自身工具链与说明位于前端目录内部；与后端网关的对接方式见 [API 参考](./reference/api.md#前端接入说明)。
