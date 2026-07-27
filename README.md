# PanMemory

## 项目简介

**PanMemory** 是一个自托管的本地基金持仓追踪系统，核心定位为"类养基宝式持仓追踪器 + 补仓止盈提示"。系统聚焦开放式公募基金，解决多账户多组合的持仓管理 + 每日涨跌查看 + 基于底仓的补仓止盈提示三大痛点。

部署模型为云端单用户（多设备可访问），架构决策详见 [CONTEXT.md](./CONTEXT.md) 与 `docs/adr/` 下的 11 篇 ADR。

## 功能特性

MVP 六大功能：

1. **多账户多组合持仓管理** — 支持支付宝 / 天天基金 / 券商等多物理账户，账户下挂虚拟组合
2. **持仓 CRUD** — 期初快照录入 + 后续交易流水录入，混合模型派生当前持仓
3. **东方财富净值抓取** — 实时估值（盘中）+ 历史净值，BackgroundService 工作日 9:30/11:30/14:30/15:30 自动同步
4. **底仓 + 补仓止盈提示** — 目标市值 ± 容差带，每日 19:00 检查触发 topup / takeprofit Alert
5. **应用内 Alert + IM Webhook 双通道** — Telegram / 钉钉 / 企微 / 飞书机器人推送
6. **ASP.NET Core Identity 认证** — 单用户 Cookie Session，浏览器自动带 cookie

## 技术栈

- **后端**：.NET 10 WebAPI + EF Core + Pomelo.EntityFrameworkCore.MySql + Serilog + Polly
- **前端**：Vite + React 19 + TypeScript + shadcn/ui + ECharts + TanStack Query + Zustand
- **数据库**：MySQL 8.x（utf8mb4 / InnoDB）
- **部署**：Nginx（反代 Kestrel :5000）+ Let's Encrypt HTTPS

## 前置依赖

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 18+](https://nodejs.org/)
- [pnpm](https://pnpm.io/)（`npm install -g pnpm`）
- [MySQL 8.x](https://dev.mysql.com/downloads/)
- EF Core 工具：`dotnet tool install --global dotnet-ef`

## 快速开始（开发环境）

### 1. 克隆仓库

```bash
git clone <repo-url> PanMemory
cd PanMemory
```

### 2. 配置后端连接串

编辑 `src/PanMemory.Api/appsettings.Development.json`（如不存在则从 `appsettings.json` 复制），修改连接串：

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Port=3306;Database=panmemory;User=root;Password=<your-password>;CharSet=utf8mb4;"
  },
  "Auth": {
    "AdminUsername": "admin",
    "AdminPassword": "<your-admin-password>"
  }
}
```

### 3. 还原依赖 + 应用迁移

```bash
dotnet restore
dotnet ef database update --project src/PanMemory.Infrastructure --startup-project src/PanMemory.Api
```

### 4. 启动后端

```bash
dotnet run --project src/PanMemory.Api
```

后端默认监听 `http://localhost:5000`，开发环境自动启用 Swagger UI（`/swagger`）。

### 5. 启动前端

```bash
cd web
pnpm install
pnpm dev
```

前端默认监听 `http://localhost:5173`，`/api` 请求通过 Vite proxy 转发到 `http://localhost:5000`。

## 生产部署

### 后端

1. 配置 `src/PanMemory.Api/appsettings.Production.json`：

   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Server=<prod-mysql>;Port=3306;Database=panmemory;User=<user>;Password=<strong-password>;CharSet=utf8mb4;"
     },
     "Auth": {
       "AdminUsername": "admin",
       "AdminPassword": "<strong-production-password>"
     }
   }
   ```

2. 发布：

   ```bash
   dotnet publish -c Release -o ./publish
   ```

3. 运行（推荐用 systemd service 守护）：

   ```bash
   dotnet ./publish/PanMemory.Api.dll
   ```

   systemd unit 示例（`/etc/systemd/system/panmemory.service`）：

   ```ini
   [Unit]
   Description=PanMemory API
   After=network.target

   [Service]
   WorkingDirectory=/opt/panmemory
   ExecStart=/usr/bin/dotnet /opt/panmemory/PanMemory.Api.dll
   Restart=always
   User=panmemory
   Environment=ASPNETCORE_ENVIRONMENT=Production

   [Install]
   WantedBy=multi-user.target
   ```

### 前端

```bash
cd web
pnpm install
pnpm build
```

将 `web/dist/` 拷贝到服务器 `/var/www/panmemory/web/dist`。

### Nginx

参考 [`deploy/nginx.conf.example`](./deploy/nginx.conf.example)，将 `panmemory.example.com` 替换为你的域名后，添加到现有 Nginx 的 `http` 块内。

申请 Let's Encrypt 证书：

```bash
sudo certbot certonly --nginx -d panmemory.example.com
```

重载 Nginx：

```bash
sudo nginx -t && sudo nginx -s reload
```

## 默认管理员

首次启动时，`DbInitializer.SeedAdminUserAsync()` 会自动从配置读取 `Auth:AdminUsername` / `Auth:AdminPassword` 创建默认管理员账户（幂等，已存在则跳过）。请务必在生产环境中将 `AdminPassword` 修改为强密码。

## 数据库迁移

应用所有迁移到目标数据库：

```bash
dotnet ef database update --project src/PanMemory.Infrastructure --startup-project src/PanMemory.Api
```

生成新迁移（修改实体后）：

```bash
dotnet ef migrations add <MigrationName> --project src/PanMemory.Infrastructure --startup-project src/PanMemory.Api
```

现有迁移：

- `20260727162825_InitialCreate` — 初始建表（accounts / portfolios / funds / holdings / transactions / nav_history / alerts + Identity 表）
- `20260727164736_AddWebhookConfig` — Webhook 配置表

## 项目结构

```
PanMemory/
├── docs/
│   ├── adr/                       # 架构决策记录（0001 ~ 0011）
│   └── agents/                    # Agent 工作流文档
├── deploy/
│   └── nginx.conf.example         # Nginx 反代配置样例
├── src/
│   ├── PanMemory.Api/             # WebAPI 入口（Controllers / Dtos / Program.cs）
│   ├── PanMemory.Domain/          # 实体 + 派生规则接口 + 规则引擎接口
│   └── PanMemory.Infrastructure/  # EF Core + Migrations + 东方财富 client + BackgroundServices
├── tests/
│   └── PanMemory.Domain.Tests/    # xUnit 单元测试
├── web/                           # Vite + React 19 + shadcn/ui 前端
├── AGENTS.md
├── CONTEXT.md                     # 项目领域知识入口 + 术语表
├── PanMemory.sln
└── README.md
```

## 开发指南

- 主要技术决策见 [`docs/adr/`](./docs/adr/)（共 11 篇 ADR）
- 术语表与项目概述见 [`CONTEXT.md`](./CONTEXT.md)
- 后端测试：`dotnet test`
- 前端 lint：`cd web && pnpm lint`

## License

MIT
