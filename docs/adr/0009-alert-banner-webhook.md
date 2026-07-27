# ADR-0009: 补仓/止盈提示 = 应用内 Banner + IM Webhook

- **状态**: SUPERSEDED（底仓/容差带概念已移除，Alert/Webhook 系统整体删除，2026-07-28。详见 [ADR-0012](0012-remove-base-position.md)）
- **日期**: 2026-07-27
- **决策者**: Lance

## 背景

Q11 选择 A+D（应用内 banner + IM webhook），覆盖纯 banner / Web Push / 邮件。

## 决策

```
触发时机:
  - 每日净值更新后（约 19:00 收盘后）自动检查
  - 用户手动触发"立即检查"

触发条件:
  - currentMarketValue < BasePosition.lowerBound → 补仓提示
  - currentMarketValue > BasePosition.upperBound → 止盈提示

去重:
  - 同一基金同一方向 24h 内只通知一次

通知渠道:
  1. 写入 DB 表 `Alert`（应用内 banner 读取）
     - Alert { id, fund_code, holding_id, type (topup|takeprofit), 
              current_value, threshold, created_at, read_at }
  2. IM Webhook（用户在设置中配置 webhook URL + secret）
     - POST { fund_name, type, current_value, threshold, deviation_pct }
     - 支持渠道：Telegram bot / 钉钉 / 企微 / 飞书

调度:
  - BackgroundService 每日 19:00 触发检查
  - 净值更新完成后串行执行
```

## 后果

- ✅ 应用内 banner 保证打开网页时一定看到
- ✅ IM webhook 实现移动端即时通知
- ✅ 单一 webhook 抽象，支持多 IM 平台
- ❌ 用户需自己配置 webhook URL（设置页要详细说明）
- ❌ BackgroundService 进程崩溃时通知丢失（v2 可加 Hangfire/重试）

## v3+ 路线图

- 用户提到后续要增加"股票盯盘"——这意味着：
  - 数据源需扩展至股票实时行情 API
  - 触发频率从"每日"升级至"盘中实时"
  - 可能需要 WebSocket 推送
  - 提示规则需扩展（如盘中涨幅突破、成交量异动）
- v3 路线图单独决策
