# ADR-0002: 持仓数据模型 = 期初快照 + 后续流水（混合 C）

- **状态**: Accepted
- **日期**: 2026-07-27
- **决策者**: Lance

## 背景

持仓数据模型有三种风格：
- A. 纯快照（snapshot）：仅记当前持仓状态，每次买卖手动修改
- B. 纯流水（ledger）：仅记交易流水，从第一笔开始累加
- C. 混合：期初一次快照 + 后续流水，系统派生当前持仓

用户在 Q3 选择了"全支持"（A+B 都支持），但在 Q3b 中接受推荐 R3：**MVP 只做混合 C，"全支持"作为 v2 路线图**。

## 决策

PanMemory 的持仓数据模型采用 **混合 C** 风格：

```
InitialSnapshot {
  fund_id: FK
  snapshot_date: Date
  shares: Decimal
  cost_per_share: Decimal       // 平均成本
  cumulative_dividend: Decimal  // 截至快照日的累计分红（可选）
}

Transaction {
  id: PK
  fund_id: FK
  date: Date
  type: Enum                     // 申购/赎回/分红再投/现金分红/修正
  shares: Decimal                // +/- 份额变动
  amount: Decimal                // +/- 现金流
  fee: Decimal                   // 手续费（可选）
  note: String
}

CurrentHolding := InitialSnapshot ⊕ Σ Transactions
```

派生规则：
- 当前份额 = snapshot.shares + Σ(transactions.shares)
- 当前成本 = snapshot.cost + Σ(purchase.amount - redemption.amount_proportional)
- 累计分红 = snapshot.cumulative_dividend + Σ(cash_dividend.amount)

## 后果

- ✅ MVP 范围聚焦，测试矩阵小
- ✅ 冷启动成本低（用户录入一次"当前持仓快照"即可）
- ✅ 后续可无缝扩展为"纯流水"模式（v2）
- ❌ 不支持历史回填到快照日之前（v1 接受）
- ❌ 不支持每基金独立选模式（v2 路线图）
