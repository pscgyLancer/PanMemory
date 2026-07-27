# ADR-0003: 技术栈 = .NET 10 WebAPI + Vite/React/TS（云端部署）

- **状态**: Accepted（v3 修订）
- **日期**: 2026-07-27
- **决策者**: Lance
- **修订历史**:
  - v1: 假设本地单机部署
  - v2: 修订为云端部署，DB 改用 MySQL（见 ADR-0006）
  - v3: UI 库锁定 shadcn/ui，图表库锁定 ECharts（参考 PanWatch，见 ADR-0010）

## 背景

Q4 用户选择 .NET 10 + React 栈（覆盖默认推荐 Python+Web）。
Q8b 澄清：项目实际部署到云服务器，MySQL/Redis 均为已部署云服务。

## 决策

```
后端:
  - .NET 10 WebAPI
  - Entity Framework Core 8+ with Pomelo.MySql provider
  - ASP.NET Core OpenAPI (Swagger)
  - 调度：BackgroundService + IHostedService（无需 Hangfire）

前端:
  - Vite + React 19 + TypeScript
  - TanStack Query（API 缓存）+ Zustand（本地状态）
  - shadcn/ui（Tailwind 原生，参考 PanWatch 选型，见 ADR-0010）
  - ECharts（v3 K 线需求 + v1 净值曲线，见 ADR-0010）
  - Tailwind CSS v4
  - 路由：React Router v7

DB:
  - MySQL 8.x（云端已部署，见 ADR-0006）

部署:
  - 云服务器（已有 MySQL/Redis infra）
  - 反向代理 + HTTPS 终端方案 TBD（Q9 待决）
  - 多设备访问：手机/桌面浏览器通用
```

## 后果

- ✅ 复用已有云 infra，部署只需 .NET app + 静态前端资源
- ✅ 多设备访问自然支持（手机/桌面浏览器）
- ❌ "本地、0 成本"原则修订为"云端复用已部署 infra"
- ❌ 需新增考虑：认证、HTTPS、域名（Q9 grill）
- ❌ AOT 部署暂不考虑（MySQL provider AOT 支持不完善）
