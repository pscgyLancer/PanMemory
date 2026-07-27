export interface Account {
  id: number
  name: string
  type: 'Alipay' | 'Tiantian' | 'Broker' | 'Other'
  createdAt: string
}

export interface Portfolio {
  id: number
  accountId: number
  name: string
  description?: string
  createdAt: string
}

export interface Fund {
  code: string
  name: string
  type: string
  latestNav: number
  latestNavDate?: string
  latestEstimation?: number
  latestEstimationTime?: string
  latestChangePct?: number
}

export interface Holding {
  id: number
  fundCode: string
  portfolioId: number
  firstBuyDate: string
  targetMarketValue: number
  tolerancePct: number
  initialSnapshotShares: number
  initialSnapshotCostPerShare: number
  initialSnapshotDate: string
  cumulativeDividend: number
}

export interface BasePositionView {
  target: number
  lowerBound: number
  upperBound: number
  status: 'InBand' | 'Topup' | 'Takeprofit'
}

export interface HoldingView {
  holdingId: number
  fundCode: string
  fundName: string
  currentShares: number
  currentMarketValue: number
  currentCost: number
  pnlToday: number
  pnlTodayPct: number
  pnlTotal: number
  pnlTotalPct: number
  basePosition: BasePositionView
  latestTransactionDate?: string
  transactionCount: number
  firstBuyDate: string
  holdingDays: number
}

export type TransactionType = 'Purchase' | 'Redemption' | 'DividendReinvest' | 'ManualDividend'

export interface Transaction {
  id: number
  holdingId: number
  date: string
  type: TransactionType
  shares: number
  pricePerShare: number
  amount: number
  fee: number
  note?: string
}

export type AlertType = 'Topup' | 'Takeprofit'

export interface Alert {
  id: number
  holdingId: number
  type: AlertType
  currentValue: number
  threshold: number
  deviationPct: number
  createdAt: string
  readAt?: string
}

export type WebhookPlatform = 'Telegram' | 'DingTalk' | 'WeCom' | 'Feishu'

export interface WebhookConfig {
  id: number
  name: string
  url: string
  secret?: string
  platform: WebhookPlatform
  enabled: boolean
  createdAt: string
}
