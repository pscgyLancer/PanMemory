# ADR-0010: PanMemory 与 PanWatch 关系 + UI/图表库最终选型

- **状态**: Accepted（v2 修订：底仓概念已移除，2026-07-28）
- **日期**: 2026-07-27
- **决策者**: Lance
- **修订历史**:
  - v1: 借鉴 PanWatch UI，全栈 .NET 重写
  - v2: 因 [ADR-0012](0012-remove-base-position.md) 移除底仓/补仓止盈，差异化定位调整

## 背景

Q12 用户指向参考项目 [PanWatch](https://github.com/TNT-Likely/PanWatch)。
Q13 用户选择 C：借鉴 PanWatch UI 模式，全栈 .NET 重写。

## PanWatch 关键事实

```
定位: 自托管 AI 盯盘助手（A 股/港/美股票为主）
栈:   FastAPI (Python) + React 18 + TS + Tailwind + shadcn/ui
存储: ./data 目录（本地）
认证: JWT (AUTH_USERNAME / AUTH_PASSWORD / JWT_SECRET)
AI:   TradingAgents (76k+ star) 多 Agent 投研框架
部署: Docker 一键
License: MIT
覆盖功能: 持仓多账户 / AI 多 Agent / 全渠道通知 / PWA / 技术指标 / 价格提醒
```

## 决策

### 1. 项目关系：C. 借鉴 UI，全栈 .NET 重写

- **不 fork PanWatch 源码**（语言割裂，放弃 .NET 优势）
- **借鉴 UI 模式 + 设计语言**：shadcn/ui + Tailwind 风格统一
- **功能按 PanMemory MVP 裁剪**：仅基金追踪 + 每日涨跌（养基宝模式，底仓/补仓止盈已移除）
- **未来 v2/v3 可借鉴 PanWatch 的某些组件设计**（如通知渠道抽象、Agent 触发模式）

### 2. UI 库：shadcn/ui

- **理由**：PanWatch 已验证适合金融应用，Tailwind 原生，定制自由
- **覆盖度**：表格、表单、对话框、卡片、tabs 等组件 shadcn/ui 完整支持
- **替代 AntD**（之前 ADR-0003 v2 待定项）

### 3. 图表库：ECharts（echarts-for-react）

- **理由**：
  1. v3 股票盯盘需 K 线，Recharts K 线弱
  2. v1 基金净值曲线（折线）+ 累计收益（面积）+ 持仓占比（饼图）ECharts 完美支持
  3. 性能优于 Recharts
- **不选 Recharts 虽与 shadcn/ui 默认推荐一致，但 v3 切换成本高**

### 4. 差异化定位

| 维度 | PanWatch | PanMemory |
|---|---|---|
| 主资产 | 股票（A/港/美） | 基金（开放式公募） |
| 核心概念 | 价格提醒 + AI Agent | 持仓追踪 + 每日涨跌（养基宝模式） |
| AI 集成 | v1 内置 TradingAgents | v2 路线图 |
| 栈 | Python | .NET 10 |
| 存储 | 本地 ./data | 云端 MySQL |
| 认证 | JWT | Cookie Session |

## 后果

- ✅ UI 风格统一借鉴成熟项目，避免从零设计
- ✅ 图表库 v1 即选定 ECharts，v3 加股票无切换成本
- ✅ 差异化清晰，不与 PanWatch 直接竞争
- ❌ shadcn/ui 部分组件需手工组合（如复杂表格的展开行、筛选）
- ❌ v1 不做 AI/股票，与 PanWatch 短期不可互换
- ❌ PanWatch 的 60% UI 借鉴度需克制——避免简单复制，要适配基金场景
