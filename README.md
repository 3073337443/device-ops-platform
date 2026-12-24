# DeviceOps

设备采集、监控、告警与指令执行平台，当前按**换电柜 / IoT 场景**做业务演示，后续可把换电模块抽离为通用设备平台的独立模块。

> 当前状态：Web API、采集端 Worker、微信小程序的主要闭环已跑通；尚未做生产部署、自动化测试和告警去重。本文档描述的是当前代码真实具备的能力。

## 1. 项目定位

一句话：**采集端把设备读数上报给 Web API，API 校验去重后写入 MySQL，超过阈值生成告警；管理端/小程序可以看设备、看遥测、处理告警并下发指令，采集端拉取并执行指令。**

当前演示场景：

- 设备 = 换电柜 / 电池（示例数据中的设备为测试设备）
- 设备分组 = 站点 / 区域
- 遥测 = 设备读数（后续可扩展为柜门状态、电池 SOC、电压、温度等）
- 告警 = 过温、离线、门故障等阈值告警
- 指令 = 开门、重启等设备控制命令

## 2. 技术栈

| 层次 | 技术 |
|---|---|
| 运行时 | .NET 10（`net10.0`） |
| Web API | ASP.NET Core Web API（Controller 模式） |
| ORM / 数据库 | EF Core 9.0.23、Pomelo.EntityFrameworkCore.MySql 9.0.0、MySQL 8.0.34 |
| 认证 | JWT Bearer（管理端接口）、`X-Api-Key`（采集端接口） |
| 密码与令牌 | `PasswordHasher<User>`、`System.IdentityModel.Tokens.Jwt` |
| 接口文档 | Swashbuckle.AspNetCore 11.0.1（Swagger UI） |
| 采集端 | .NET Worker Service（`BackgroundService` + `IHttpClientFactory`） |
| 小程序 | 微信小程序原生（JS + WXML + WXSS） |
| 数据库迁移 | `dotnet-ef` 本地工具，Code First Migrations |
| 验证工具 | Swagger、Postman、MySQL 客户端 |

> 项目没有引入 Java、Redis、消息队列、Docker、微服务等当前阶段不需要的组件。

## 3. 已实现功能

- **认证**
  - `POST /api/auth/login`：用户名密码登录，签发 JWT。
  - JWT 校验 issuer、audience、签名、有效期。
  - 采集端接口使用 `X-Api-Key`，与用户 JWT 分离。
  - 启动时若 `users` 表为空，使用 `PasswordHasher<User>` 创建管理员 `admin`。
- **设备分组**
  - 列表、详情、分组下设备查询、新增。
  - 分组更新/删除尚未实现。
- **设备**
  - 完整 CRUD：列表、详情、新增、更新、删除。
  - 分组存在性校验；阈值关系校验（`criticalThreshold >= warningThreshold`）。
  - 按设备查询遥测历史，支持时间范围过滤和分页。
- **遥测**
  - `POST /api/telemetry/batch` 批量上报（最多 500 条）。
  - 校验设备是否存在。
  - 基于 `(DeviceId, SampleId)` 做幂等去重，同时拦住数据库已有重复和同批重复。
  - 入库时按设备阈值生成 WARNING / CRITICAL 告警，与遥测在同一次 `SaveChangesAsync` 保存。
- **告警**
  - 列表，支持 `status`、`deviceId` 过滤与分页。
  - 状态机：`Open → Ack → Resolved`。
  - 记录确认/解决时间；非法状态流转返回 400，不存在返回 404。
- **指令**
  - 创建指令（Pending）、列表、详情。
  - 采集端拉取待执行指令并标记 Sent。
  - 采集端回报结果，状态变为 Completed / Failed，记录完成时间和结果消息。
- **看板**
  - `GET /api/dashboard/summary`：设备数、启用设备数、近 24 小时遥测数、未处理告警数、WARNING/CRITICAL 数、最近 5 条告警。
- **采集端 Worker**
  - 按配置的设备 ID 定时生成模拟读数并批量上报。
  - 断网/API 不可用时把待发送样本写入 `offline-queue.json`，恢复后自动补传。
  - 定时拉取待执行指令，模拟执行并回报结果。
- **微信小程序**
  - 登录页：账号密码登录，保存 JWT。
  - 设备列表页：显示设备卡片，进入详情。
  - 设备详情页：设备信息、最近遥测、最近指令、下发“开门/重启”指令。
  - 告警页：告警列表、确认、解决。
  - 请求封装：统一 baseUrl、Bearer token、401 跳回登录。

## 4. 架构与数据流

```text
┌──────────────────────┐        HTTP + X-Api-Key         ┌──────────────────────┐
│  DeviceOps.Collector │ ──────────────────────────────> │   DeviceOps.Api      │
│  Worker Service      │ <────────────────────────────── │   ASP.NET Core       │
│  - 模拟采集           │        指令轮询 / 结果回报        │   Controllers        │
│  - 离线队列补传       │                                 │   JWT + ApiKey Auth  │
└──────────────────────┘                                 └──────────┬───────────┘
                                                                   │ EF Core 9 + Pomelo
                                                                   ▼
┌──────────────────────┐        HTTP + JWT               ┌──────────────────────┐
│  微信小程序 / Postman  │ ──────────────────────────────> │      MySQL 8          │
│  - 登录/设备/详情/告警 │ <────────────────────────────── │  users / devicegroups │
│  - 下发指令            │                                 │  devices / telemetry  │
└──────────────────────┘                                 │  alarms / commands    │
                                                         └──────────────────────┘
```

关键设计：

- 管理端和采集端使用两套认证：JWT 给“人”，API Key 给“设备/采集端”。
- 遥测入库时同步判定阈值，遥测与告警在同一事务提交。
- 采集端把设备协议与 HTTP 上报隔离；后续接入真实 Modbus/串口/OPC UA 时只替换采集端读设备部分。
- 换电专属表（站点、电池、仓位、订单）将作为独立模块新增，核心表保持通用。

## 5. 目录结构

```text
DeviceOps/
├─ DeviceOps.sln
├─ src/
│  ├─ DeviceOps.Api/
│  │  ├─ Auth/                  JWT、API Key 认证
│  │  ├─ Contracts/             请求/响应 DTO
│  │  ├─ Controllers/           Auth / Devices / DeviceGroups / Telemetry / Alarms / Commands / Dashboard / Collector
│  │  ├─ Data/                  AppDbContext、DbSeeder、Migrations
│  │  ├─ Domain/                Enums、Entities
│  │  ├─ Middleware/            预留
│  │  └─ Program.cs
│  └─ DeviceOps.Collector/
│     ├─ CollectorWorker.cs     采集循环、指令轮询
│     ├─ FileOfflineQueue.cs    离线队列
│     └─ Models.cs
├─ miniprogram/
│  ├─ pages/login/              登录
│  ├─ pages/devices/            设备列表
│  ├─ pages/device-detail/      设备详情 + 指令
│  ├─ pages/alarms/             告警列表 + 确认/解决
│  └─ utils/request.js          请求封装
├─ sql/
│  ├─ init_tables.sql           最初手写的建表脚本（了解 DDL 用）
│  └─ queries.sql               三条手写查询
└─ postman/                     Postman 工作区文件
```

## 6. 快速开始

### 6.1 环境要求

- Windows 10/11（当前开发环境）或 Linux
- .NET SDK 10.0.x
- MySQL 8.0.x（本机服务）
- 微信开发者工具（运行小程序）
- Postman（可选，调 API 用）

### 6.2 准备 MySQL 数据库与账号

用管理员账号登录 MySQL 后执行（把密码换成你自己的强密码）：

```sql
CREATE DATABASE IF NOT EXISTS devicevision
  CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

CREATE USER IF NOT EXISTS 'devicevision'@'localhost' IDENTIFIED BY '换成强密码';
GRANT ALL PRIVILEGES ON devicevision.* TO 'devicevision'@'localhost';
FLUSH PRIVILEGES;
```

### 6.3 API：配置用户机密并执行迁移

以下命令都在仓库根目录执行；所有密钥都放在本机 user-secrets，不写入仓库：

```powershell
# 1. 还原 EF 工具
dotnet tool restore

# 2. 配置 API 用户机密
cd src\DeviceOps.Api
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost;Port=3306;Database=devicevision;User=devicevision;Password=你的数据库密码;"
dotnet user-secrets set "Jwt:Key" "至少32位的随机字符串"
dotnet user-secrets set "Jwt:Issuer" "DeviceOps"
dotnet user-secrets set "Jwt:Audience" "DeviceOpsClients"
dotnet user-secrets set "Jwt:ExpiryMinutes" "60"
dotnet user-secrets set "Seed:AdminPassword" "你给 admin 设置的强密码"
dotnet user-secrets set "Collector:ApiKey" "至少32位的采集端随机 Key"
cd ..\..

# 3. 应用数据库迁移（InitialCreate + AddCommands）
dotnet ef database update --project src\DeviceOps.Api --startup-project src\DeviceOps.Api
```

> 启动 API 时若 `users` 表为空，会自动创建 `admin` 账号；数据库中已有用户时不会再重复创建。修改 `Seed:AdminPassword` 不会更新已存在的 admin 密码。

### 6.4 启动 API

```powershell
dotnet run --project src\DeviceOps.Api
```

- 地址：`http://localhost:5045`
- Swagger（仅 Development）：`http://localhost:5045/swagger/index.html`
- 登录：`POST /api/auth/login`，Body：`{"username":"admin","password":"你设置的密码"}`

### 6.5 启动采集端

采集端需要 API Key，方式二选一：

```powershell
# 方式一：当前终端临时设置环境变量
$line = dotnet user-secrets list --project src\DeviceOps.Api | Where-Object { $_ -match '^Collector:ApiKey\s*=' } | Select-Object -First 1
$env:Api__ApiKey = ($line -replace '^Collector:ApiKey\s*=\s*', '').Trim()

# 方式二：手动设置
# $env:Api__ApiKey = "你的 Collector:ApiKey"

dotnet run --project src\DeviceOps.Collector
```

采集端配置在 `src/DeviceOps.Collector/appsettings.json`：

- `Api:BaseUrl`：默认 `http://localhost:5045`
- `Collector:DeviceIds`：默认 `[2]`
- `Collector:IntervalSeconds`：默认 `5`

离线队列文件生成在采集端运行目录的 `offline-queue.json`，成功补传或清空后自动删除。

### 6.6 启动微信小程序

1. 打开微信开发者工具，导入 `miniprogram` 目录。
2. AppID 选测试号或自己的 AppID。
3. 右上角“详情 → 本地设置”勾选“不校验合法域名、web-view（业务域名）、TLS 版本以及 HTTPS 证书”。
4. `utils/request.js` 中 `BASE_URL` 默认是 `http://localhost:5045`；真机或部署后改成 HTTPS 域名。
5. 编译后用 `admin` 和 `Seed:AdminPassword` 登录。

## 7. 演示路径

1. 启动 API 和采集端，小程序登录。
2. 设备列表看到设备；进入详情查看最近遥测。
3. 点“开门”或“重启”下发指令，采集端 5 秒内拉取并执行，页面刷新后状态变为“已完成”。
4. 采集端上报值超过阈值时，API 自动生成告警；在“告警”页确认、解决。
5. 用 Postman/Swagger 调用 `GET /api/dashboard/summary` 查看看板汇总。

## 8. API 一览

| 方法 | 路径 | 认证 | 说明 |
|---|---|---|---|
| POST | `/api/auth/login` | 匿名 | 登录，返回 JWT |
| GET | `/api/devicegroups` | JWT | 分组列表 |
| GET | `/api/devicegroups/{id}` | JWT | 分组详情 |
| GET | `/api/devicegroups/{id}/devices` | JWT | 分组下设备 |
| POST | `/api/devicegroups` | JWT | 新增分组 |
| GET | `/api/devices` | JWT | 设备列表 |
| GET | `/api/devices/{id}` | JWT | 设备详情 |
| POST | `/api/devices` | JWT | 新增设备 |
| PUT | `/api/devices/{id}` | JWT | 更新设备 |
| DELETE | `/api/devices/{id}` | JWT | 删除设备 |
| GET | `/api/devices/{id}/telemetry` | JWT | 设备遥测历史（`fromUtc`/`toUtc`/`page`/`pageSize`） |
| POST | `/api/telemetry/batch` | `X-Api-Key` | 批量上报遥测（最多 500 条，幂等去重） |
| GET | `/api/alarms` | JWT | 告警列表（`status`/`deviceId`/分页） |
| POST | `/api/alarms/{id}/ack` | JWT | 确认告警（Open → Ack） |
| POST | `/api/alarms/{id}/resolve` | JWT | 解决告警（Ack → Resolved） |
| POST | `/api/commands` | JWT | 创建指令 |
| GET | `/api/commands` | JWT | 指令列表（`deviceId`/`status`/分页） |
| GET | `/api/commands/{id}` | JWT | 指令详情 |
| GET | `/api/collector/commands/pending?deviceId=` | `X-Api-Key` | 采集端拉取待执行指令并标记 Sent |
| POST | `/api/collector/commands/{id}/complete` | `X-Api-Key` | 采集端回报执行结果 |
| GET | `/api/dashboard/summary` | JWT | 看板汇总 |

> 枚举当前以数字形式返回，例如 `CommandStatus`: 0 Pending、1 Sent、2 Completed、3 Failed；`AlarmStatus`: 0 Open、1 Ack、2 Resolved；`AlarmLevel`: 0 Info、1 Warning、2 Critical。

## 9. 配置项

| 配置键 | 用途 | 本机存放位置 |
|---|---|---|
| `ConnectionStrings:Default` | MySQL 连接串 | API user-secrets |
| `Jwt:Key` | JWT 签名密钥，至少 32 字符 | API user-secrets |
| `Jwt:Issuer` | JWT 签发者 | API user-secrets / 环境变量 |
| `Jwt:Audience` | JWT 受众 | API user-secrets / 环境变量 |
| `Jwt:ExpiryMinutes` | token 有效期（分钟） | API user-secrets / 环境变量 |
| `Seed:AdminPassword` | 首次创建 admin 的密码 | API user-secrets |
| `Collector:ApiKey` | 采集端 API Key | API user-secrets |
| `Api:BaseUrl` | 采集端访问 API 的地址 | Collector appsettings |
| `Collector:DeviceIds` | 采集端模拟设备列表 | Collector appsettings |
| `Collector:IntervalSeconds` | 采集周期（秒） | Collector appsettings |
| `Api__ApiKey` | 采集端运行时读取的 API Key | 当前终端环境变量 |

## 10. 已知限制

- **未做告警去重**：同一设备连续超阈值会为每条遥测生成新的 OPEN 告警，告警列表可能出现大量重复告警；生产前应按“设备 + 级别 + 时间窗口”合并或只保留一条未处理告警。
- **模拟测试限制**：采集端生成的是 50–100 的随机读数，指令执行只是延迟 300ms 后回报 `simulated ... ok`，没有真实 Modbus/串口/PLC 设备；小程序使用账号密码登录，未接入 `wx.login → code2Session`。
- **权限粒度有限**：目前 `[Authorize]` 只校验已登录，`Admin/Operator/Viewer` 角色已写入 JWT，但尚未配置按角色授权策略。
- **无自动化测试**：当前验证依赖 Swagger/Postman 和手工 SQL；测试项目和 CI 尚未建立。
- **未做生产部署**：仓库暂无 Dockerfile、docker-compose、Nginx 配置和 HTTPS/备份脚本；Swagger 只在 Development 开启。
- **分组编辑/删除未实现**：分组目前只支持列表、详情、分组下设备和新增。
- **无告警推送**：告警需要手动刷新列表查看，未接订阅消息或 WebSocket/SignalR。
- **无数据保留策略**：`telemetry` 会持续增长，尚未做归档、清理或分区。

## 11. 云服务器部署建议

### 11.1 推荐配置

| 项目 | 建议 |
|---|---|
| 操作系统 | Ubuntu 22.04 / 24.04 LTS（或 Debian 12） |
| CPU / 内存 | **2 核 4GB 起步**；2 核 2GB 仅适合演示，需加 2GB swap，且建议在本机 `dotnet publish` 后上传，不在服务器上编译 |
| 磁盘 | 40–60GB SSD/ESSD |
| 带宽 | 3–5Mbps 固定带宽足够演示 |
| 公网 IP | 1 个 |
| 组件 | Nginx + API + Collector + MySQL 8 同机 |

当前只有 1–2 台模拟设备、5 秒一条遥测，**2C4G 绰绰有余**。按 100 台设备、5 秒一条估算约 1.7M 行/天，遥测表会持续增长，40GB 磁盘需要配合定期清理/归档；如果设备量到千级、秒级上报，再升级到 4C8G 并考虑批量写入、分区或消息队列。

### 11.2 端口与安全

- 安全组只开放 `80/443`（以及你的 SSH 端口）。
- API 只监听 `127.0.0.1:5045`，由 Nginx 反向代理到 `https://你的域名`。
- MySQL `3306` 只监听本机，不对公网开放。
- 建议关闭 MySQL root 远程登录，使用最小权限的 `devicevision` 账号。
- `Jwt:Key`、`Collector:ApiKey`、`Seed:AdminPassword`、数据库密码通过环境变量或 systemd `EnvironmentFile` 注入，不放进仓库。

### 11.3 上线注意事项

- 小程序正式版请求域名必须是 **HTTPS**，且需要在小程序后台配置 request 合法域名；中国大陆服务器绑定域名还需要完成 ICP 备案，直接用 IP 不能作为小程序合法域名。
- 发布时使用 `dotnet publish -c Release`，API 用 systemd 或 Docker 守护，Collector 同样需要长期运行。
- 先跑通“API + MySQL + 采集端 + 小程序 HTTPS 登录/遥测/告警/指令”，再考虑告警去重、备份、日志轮转和监控。
- 后续若加入视觉检测/ONNX，不建议塞进这台 2C4G 服务器；推理放在工作站或边缘设备，服务器只负责检测记录入库和查询。

## 12. 后续计划

1. 告警去重与未处理告警合并策略。
2. 增加按角色授权（Admin/Operator/Viewer）。
3. 补充集成测试与 GitHub Actions。
4. Docker Compose、Nginx、HTTPS、日志与数据库备份。
5. 换电模块：站点、电池、仓位、订单与小程序换电流程。
6. 视觉模块与检测记录接入同一平台（阶段 4–5）。
