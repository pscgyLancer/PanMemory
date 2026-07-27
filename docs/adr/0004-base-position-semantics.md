# ADR-0004: 底仓语义 = 目标市值 + 容差带

- **状态**: SUPERSEDED（被 [ADR-0012](0012-remove-base-position.md) 取代，2026-07-28）
- **日期**: 2026-07-27
- **决策者**: Lance

## 背景

Q2 中用户初选"市值"作为底仓语义，但当时未考虑补仓/止盈提示需求。
Q5 中补仓/止盈提示回归 MVP，Q6 中重新评估并最终接受推荐：**目标市值 + 容差带**。

## 决策

```csharp
public record BasePosition
{
    public Guid FundId { get; init; }
    public decimal TargetMarketValue { get; init; }   // 目标市值（元）
    public decimal TolerancePct { get; init; } = 0.10m; // 容差百分比，默认 10%

    // 派生属性
    public decimal LowerBound => TargetMarketValue * (1 - TolerancePct);
    public decimal UpperBound => TargetMarketValue * (1 + TolerancePct);
}

// 派生规则：
//   currentMarketValue = currentShares * currentNAV
//   if currentMarketValue < LowerBound → 触发补仓提示
//   if currentMarketValue > UpperBound → 触发止盈提示
//   else → 不提示
```

## 关键设计原则

1. **目标值是用户设定的常量**，不随行情波动，作为真正的"基准"
2. **容差带避免打扰**：默认 ±10%，用户可调
3. **底仓与 InitialSnapshot/Transaction 解耦**：底仓是配置项，不参与持仓派生
4. **每只基金可选设置底仓**：未设置 = 无提示

## 后果

- ✅ 数据模型简洁，仅 2 个核心字段（target + tolerance）
- ✅ 与 ADR-0002 的派生模型无耦合
- ✅ 默认容差 10% 符合真实投资行为
- ✅ 用户可关闭某基金的提示（不设置 BasePosition 即可）
- ❌ 不支持"阶梯式补仓"（如跌 10% 补 1/3，跌 20% 补 1/2）—— v2 路线图
