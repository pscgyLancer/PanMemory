# CONTEXT — PanMemory

> 本文件是项目领域知识的入口。包含项目概述、术语表（glossary）、路线图。
> 每个术语在 ADR 中首次出现时定义；ADR 冲突应在 PR/issue 中显式标记。

## 项目概述

**PanMemory** 是一个自托管的本地基金持仓追踪系统，核心定位为"类养基宝式持仓追踪器 + 补仓止盈提示"。

- **核心痛点**：管理多账户多组合的基金持仓 + 看每日涨跌 + 基于底仓的补仓止盈提示
- **差异化**：与 [PanWatch](https://github.com/TNT-Likely/PanWatch)（股票为主 + AI 优先）不同，PanMemory 聚焦开放式公募基金 + 底仓概念
- **MVP 范围**：见 [ADR-0001](docs/adr/0001-core-motivation.md) v4
- **技术栈**：.NET 10 WebAPI + Vite/React/TS + shadcn/ui + ECharts + MySQL 云端，见 [ADR-0003](docs/adr/0003-tech-stack-dotnet-react.md) v3
- **部署**：云端单用户（多设备可访问），Nginx 反代 + ASP.NET Core Identity Cookie，见 [ADR-0007](docs/adr/0007-nginx-cookie-auth.md)

## 已定义术语

- **持仓 (Holding)**: 用户在某只基金上的当前持有状态。由 `InitialSnapshot ⊕ Σ Transactions` 派生（见 [ADR-0002](docs/adr/0002-data-model-mixed.md)）。
  - 字段：份额 (shares)、平均成本 (cost_per_share)、累计分红 (cumulative_dividend)
- **期初快照 (Initial Snapshot)**: 用户初次录入的当前持仓状态，作为后续累加的起点。
- **交易 (Transaction)**: 用户在某基金上的一次操作记录（申购/赎回/分红等）。录入交易后自动更新持仓（见 [ADR-0014](docs/adr/0014-transaction-driven-holding.md)）。
- **净值 (NAV)**: 单位净值，基金每份的价格。
- **底仓 (Base Position)**: 目标市值 + 容差带。例如 "目标 10000 元 ± 10%"（见 [ADR-0004](docs/adr/0004-base-position-semantics.md)）。
- **补仓 (Top-up)**: 当前市值 < 底仓下限（target × 0.9）时触发的买入提示
- **止盈 (Take-profit)**: 当前市值 > 底仓上限（target × 1.1）时触发的卖出提示
- **容差带 (Tolerance Band)**: `[target × (1-tolerance), target × (1+tolerance)]` 区间，区间内不提示
- **基金类型范围**: 仅开放式公募基金（股票型/混合型/债券型/指数型/QDII/ETF联接），见 [ADR-0005](docs/adr/0005-fund-scope-open-end.md)
- **DB**: MySQL 8.x（云端已部署），见 [ADR-0006](docs/adr/0006-db-mysql-cloud.md)
- **部署模型**: 云端单用户（多设备可访问），见 [ADR-0003](docs/adr/0003-tech-stack-dotnet-react.md) v2
- **反代 + 认证**: Nginx（用户已有）+ ASP.NET Core Identity Cookie Session，见 [ADR-0007](docs/adr/0007-nginx-cookie-auth.md)
- **账户 (Account)**: 真实物理账户（支付宝/天天基金/券商），见 [ADR-0008](docs/adr/0008-multi-account-portfolio.md)
- **组合 (Portfolio)**: 虚拟逻辑分组（长期投资/短线操作），归属于 Account，见 [ADR-0008](docs/adr/0008-multi-account-portfolio.md)
- **基金 (Fund)**: 基金基本信息（代码、名称、类型、最新净值缓存），跨账户去重
- **每日涨跌 (Daily P&L)**: 4 个核心指标（当日盈亏/涨幅、累计盈亏/涨幅），见 [ADR-0011](docs/adr/0011-data-source-scheduling-metrics.md)
- **数据源**: 东方财富 fund API（实时估值 + 历史净值），见 [ADR-0011](docs/adr/0011-data-source-scheduling-metrics.md)
- **调度**: BackgroundService，9:30/11:30/14:30/15:30 抓净值，19:00 检查补仓止盈，仅工作日
- **提示 (Alert)**: 应用内 banner + IM webhook 双通道，见 [ADR-0009](docs/adr/0009-alert-banner-webhook.md)
- **UI 库**: shadcn/ui（Tailwind 原生，参考 PanWatch），见 [ADR-0010](docs/adr/0010-panwatch-relation-ui-chart.md)
- **图表库**: ECharts（echarts-for-react 包装），见 [ADR-0010](docs/adr/0010-panwatch-relation-ui-chart.md)
- **参考项目 (Reference)**: [PanWatch](https://github.com/TNT-Likely/PanWatch)，借鉴 UI 模式不 fork 源码

## v2/v3 路线图

- **v2**: AI 集成（含今日操作建议 + 每日复盘 AI 版）、舆情分析、每基金独立选 snapshot/ledger 模式、货币基金、ETF 场内、交易截图批量加减仓、全局交易汇总统计 + 资金走势图
- **v3+**: 股票盯盘（实时行情、盘中提示、WebSocket 推送）

## 待定义（TBD）

（已无关键 TBD 项，所有战略性决策已落地为 [ADR-0001](docs/adr/0001-core-motivation.md) ~ [ADR-0011](docs/adr/0011-data-source-scheduling-metrics.md)）
