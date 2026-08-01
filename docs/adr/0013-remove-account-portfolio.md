# ADR-0013: 移除 Account/Portfolio 层级（养基宝模式）

- **状态**: Rejected（被 [ADR-0014](0014-transaction-driven-holding.md) 推翻）
- **日期**: 2026-07-28
- **决策者**: Lance
- **取代**: [ADR-0008](0008-multi-account-portfolio.md)
- **被推翻原因**: 养基宝实际有 Account（多平台账户），用户确认保留 Account → Holding 两层结构

## 背景

ADR-0008 引入 Account（物理账户）→ Portfolio（虚拟组合）→ Holding 三层结构，覆盖多账户多组合的复杂场景。

实践中发现：
1. 单用户自托管场景下，物理账户区分意义有限——用户更关心"我持有这只基金多少"而非"在哪个账户里"
2. 三层嵌套增加了录入成本（先建账户、再建组合、最后建持仓）和查询复杂度
3. 同一基金跨账户/组合的"合并视图"需要特殊聚合，实现成本高
4. 用户实际使用习惯更接近"养基宝"模式：直接录入基金 + 持有金额 + 累计收益即可

## 决策

**彻底移除 Account/Portfolio 层级，Holding 直接独立存在：**

1. 删除实体：`Account`、`Portfolio`
2. 删除枚举：`AccountType`
3. 删除字段：`Holding.PortfolioId`、`Holding.Portfolio` 导航属性
4. 删除控制器：`AccountsController`、`PortfoliosController`
5. 删除 DTO：`AccountDto`、`CreateAccountDto`、`UpdateAccountDto`、`PortfolioDto`、`CreatePortfolioDto`、`UpdatePortfolioDto`
6. 删除表：`accounts`、`portfolios`
7. 删除列：`holdings.portfolio_id`

同时简化 Holding 录入为"养基宝模式"（用户只填 3 字段）：
- 用户录入：`fundCode`、`currentMarketValue`（持有金额）、`totalPnl`（持有收益）
- 后端反推期初快照：
  - `shares = currentMarketValue / latestNav`
  - `totalCost = currentMarketValue - totalPnl`
  - `costPerShare = totalCost / shares`

新增字段：
- `Holding.CurrentMarketValue`：用户录入的持有金额
- `Holding.TotalPnl`：用户录入的持有收益
- `Holding.UpdatedAt`：最后更新时间

## 后果

- ✅ 数据模型扁平化，Holding 直接顶级存在
- ✅ 录入成本极低（3 字段即可）
- ✅ 查询无需 JOIN，直接 SELECT
- ✅ 与养基宝用户习惯一致
- ❌ 失去多账户多组合的物理/逻辑区分能力（如需可在 v2 引入 tag/label 机制）
- ❌ 用户需自行更新 currentMarketValue/totalPnl（每次想刷新数据时）

## 升级路径

如未来需要重新引入分组：
- 不再使用"账户/组合"强层级，改为扁平的 `tag` 字段（多对多）
- 同一基金可在多个 tag 下展示，天然支持合并视图
