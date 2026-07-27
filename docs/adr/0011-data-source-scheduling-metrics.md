# ADR-0011: 数据源 + 调度 + 涨跌展示指标 + 持仓列表 schema

- **状态**: Accepted
- **日期**: 2026-07-27
- **决策者**: Lance

## 背景

Q14 用户选择 B（历史净值 + 实时估值）。
Q15 用户决定今日操作建议 + 每日复盘推迟到 v2 与 AI 集成一起做。
用户提供参考表格列，含 11 列字段。

## 决策

### 1. 数据源：东方财富 fund API（B 方案）

```
端点:
  实时估值:  https://fundgz.1234567.com.cn/js/{fund_code}.js?rt={ts}
    返回: jsonp 包装的 { fundcode, name, jzrq, dwjz, gsz, gszzl, gztime }
    字段:
      - dwjz: 单位净值 (上一日)
      - gsz:  估算值 (盘中实时)
      - gszzl: 估算涨幅 %
      - gztime: 估值时间 HH:MM

  历史净值:  https://api.fund.eastmoney.com/f10/lsjz
    参数: fund_code, page_index, page_size, start_date, end_date
    返回: 净值历史列表 (date, unit_nav, cumulative_nav, change_pct)
```

### 2. 调度策略

```
BackgroundService 调度时点（仅工作日，工作日判断用中国节假日表）:
  09:30  抓实时估值 (盘中刷新，每 5 分钟轮询)
  11:30  抓午间估值 (午盘前)
  14:30  抓尾盘估值 (尾盘前)
  15:30  抓当日净值 (收盘后正式净值)
  19:00  触发补仓止盈检查 (依赖 15:30 数据)
  22:00 一次性补全历史净值 (仅初次部署时)

降级策略:
  实时估值接口失败 → 沿用上一日净值
  历史净值接口失败 → 跳过历史补全，不影响当日抓取
```

### 3. 数据表设计

```sql
NavHistory {
  fund_code:    FK → Fund
  date:         date
  unit_nav:     decimal(10, 4)
  cumulative_nav: decimal(10, 4) NULL
  change_pct:   decimal(6, 2) NULL  -- 当日涨幅 %
  PRIMARY KEY (fund_code, date)
}

-- Fund 表新增字段（缓存最新净值，避免每次查询 NavHistory）
Fund {
  ...
  latest_nav:        decimal(10, 4)  -- 最新单位净值
  latest_nav_date:   date
  latest_estimation: decimal(10, 4)  -- 盘中估算值（NULL if 收盘后）
  latest_estimation_time: datetime
  latest_change_pct: decimal(6, 2)  -- 当日涨幅 %
}

-- Holding 表新增字段
Holding {
  ...
  first_buy_date: date   -- 首次买入日期（用于计算持有天数）
}
```

### 4. 每日涨跌展示指标（4 个核心，存于派生 DTO）

```
1. 当日盈亏 (¥)   = Σ holdings: current_shares × (today_nav − yesterday_nav)
2. 当日涨幅 (%)   = 当日盈亏 / Σ holdings: current_shares × yesterday_nav
3. 累计盈亏 (¥)   = Σ holdings: current_market_value − total_cost
4. 累计涨幅 (%)   = 累计盈亏 / Σ holdings: total_cost

口径说明:
  - "昨日持有(元)" = current_shares × yesterday_nav（按今日份额，便于今日盈亏 = 当前持有 − 昨日持有）
  - "持有天数"   = today − first_buy_date
  - "操作次数"   = COUNT(Transaction) WHERE holding_id = X
  - "最近操作日期" = MAX(Transaction.date)
```

### 5. 持仓列表表格（11 列 + 操作按钮）

```
| 基金名称 | 基金代码 | 底仓(元) | 当前持有(元) | 昨日持有(元) | 持有份额 | 昨日涨跌 | 买入日期 | 持有天数 | 最近操作日期 | 操作次数 | 操作 |
```

操作列按钮：编辑 / 录入交易 / 详情 / 删除

## 后果

- ✅ 数据源业界事实标准，长期稳定
- ✅ 工作日判断避免节假日无效抓取
- ✅ 4 个核心指标符合养基宝用户习惯
- ✅ 持仓列表 11 列覆盖用户参考字段
- ❌ 节假日表需每年更新（可用 Nager.Date NuGet 包）
- ❌ Fund 表缓存字段需与 NavHistory 保持一致（写入时同步）
- ❌ "今日操作建议 + 每日复盘"推迟到 v2，MVP 不含
