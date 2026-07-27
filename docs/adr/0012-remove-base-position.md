# ADR-0012: 移除底仓/容差带概念

- **状态**: Accepted
- **日期**: 2026-07-28
- **决策者**: Lance
- **取代**: [ADR-0004](0004-base-position-semantics.md)、[ADR-0009](0009-alert-banner-webhook.md)

## 背景

ADR-0004 引入"目标市值 + 容差带"作为底仓语义，配合 ADR-0009 的 Alert + Webhook 实现补仓/止盈提示。

实践中发现：
1. 用户实际使用习惯更接近"养基宝"模式：录入持有金额和累计收益，关注每日涨跌，不需要严格的容差带提示
2. Alert + Webhook 系统引入了 AlertEngine、AlertCheckBackgroundService、WebhookNotifier、WebhookConfig 等大量代码与表，复杂度高
3. fundgz 实时估值接口已于 2026-07-21 被东方财富下线，盘中触发条件已失效

## 决策

**彻底移除底仓/容差带概念及相关的 Alert/Webhook 系统：**

1. 删除字段：`Holding.TargetMarketValue`、`Holding.TolerancePct`
2. 删除实体：`Alert`、`WebhookConfig`
3. 删除枚举：`AlertType`、`WebhookPlatform`
4. 删除服务：`IAlertEngine`、`AlertEngine`、`IWebhookNotifier`、`WebhookNotifier`
5. 删除后台服务：`AlertCheckBackgroundService`
6. 删除控制器：`WebhooksController`
7. 删除表：`alerts`、`webhook_configs`
8. 删除列：`holdings.target_market_value`、`holdings.tolerance_pct`

## 后果

- ✅ 代码量大幅减少，维护成本降低
- ✅ 数据模型简洁，Holding 专注于"持有状态"本身
- ✅ 移除已失效的 fundgz 盘中估值依赖
- ❌ 失去自动补仓/止盈提示功能（用户需自行根据每日涨跌判断）
- ❌ 失去 IM 推送通知能力（如需可在 v2 重新引入更通用的通知机制）

## 升级路径

如未来需要重新引入提示功能：
- 不再绑定"底仓"概念，可考虑"价格提醒"通用模型（参考 PanWatch）
- 通知抽象独立于业务规则，支持多渠道
