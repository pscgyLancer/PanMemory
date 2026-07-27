# ADR-0008: 多账户 + 多组合（Portfolio）支持

- **状态**: SUPERSEDED（被 [ADR-0013](0013-remove-account-portfolio.md) 取代，2026-07-28）
- **日期**: 2026-07-27
- **决策者**: Lance

## 背景

Q10 用户选择 C（多账户+多组合），覆盖推荐 B（仅多组合）。
理由：用户在多个真实账户（支付宝/天天基金/券商）持有基金，需区分物理来源。

## 决策

```
Account {                       // 真实账户（支付宝/天天基金/券商）
  id: PK
  name: string                  // "支付宝"、"天天基金"
  type: enum                    // 支付宝/天天基金/券商/其他
  created_at: datetime
}

Portfolio {                     // 虚拟组合（长期投资/短线操作）
  id: PK
  account_id: FK → Account
  name: string
  description: string?
  created_at: datetime
}

Fund {                          // 基金基本信息（去重）
  code: PK                      // 基金代码，如 "000001"
  name: string
  type: enum                    // 股票型/混合型/债券型/指数型/QDII/ETF联接
  latest_nav: decimal           // 最新单位净值（缓存）
  latest_nav_date: date
}

Holding {                       // 持仓（一份在某账户+某组合下）
  id: PK
  fund_code: FK → Fund
  portfolio_id: FK → Portfolio
  initial_snapshot: ...         // 见 ADR-0002
  // 派生：current_shares, current_cost 等通过 snapshot + Σ transactions 计算
}
```

派生规则：
- 总资产 = Σ Account.Σ Portfolio.Σ Holding.currentMarketValue
- 账户视图 = 单 Account 下所有 Holding 聚合
- 组合视图 = 单 Portfolio 下所有 Holding 聚合
- 基金视图 = 跨所有账户/组合的同一 fund_code 聚合

## 后果

- ✅ 真实场景建模准确，区分支付宝/天天基金/券商
- ✅ Fund 表去重，避免同一基金信息冗余
- ✅ 多种聚合视图自然支持
- ❌ schema 复杂度增加（3 层嵌套：Account → Portfolio → Holding）
- ❌ 同一基金跨账户的"合并视图"需特殊聚合查询
- ❌ 数据模型与 ADR-0002 的 InitialSnapshot/Transaction 直接合并到 Holding 实体内
