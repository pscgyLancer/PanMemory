export interface Fund {
  code: string
  name: string
  type: string
  latestNav: number
  latestNavDate?: string
  latestEstimation?: number
  latestEstimationTime?: string
  latestChangePct?: number
  latestNavChangePct?: number
  previousChangePct?: number
}

export interface Account {
  id: number
  name: string
  createdAt: string
}

export interface Holding {
  id: number
  accountId: number
  fundCode: string
  firstBuyDate: string
  currentMarketValue: number    // 持有金额
  totalPnl: number              // 持有收益
  updatedAt: string
}

export interface HoldingView {
  holdingId: number
  accountId: number
  accountName: string
  fundCode: string
  fundName: string
  currentShares: number
  currentMarketValue: number
  currentCost: number
  latestEstimation?: number
  pnlToday: number
  pnlTodayPct: number
  estimatedPnlToday: number
  estimatedPnlTodayPct: number
  pnlTotal: number
  pnlTotalPct: number
  weekReturn: number
  weekReturnPct: number
  monthReturn: number
  monthReturnPct: number
  yearReturn: number
  yearReturnPct: number
  latestTransactionDate: string | null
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

export interface GlobalTransaction {
  id: number
  holdingId: number
  fundCode: string
  fundName: string
  accountName: string
  date: string
  type: TransactionType
  shares: number
  pricePerShare: number
  amount: number
  fee: number
  note?: string
}

// 截图同步（ADR-0014）
export interface SyncParseItem {
  fundCode: string
  fundName: string
  marketValue: number
  pnl: number
  holdingId: number | null
  exists: boolean
}

export type SyncAction = 'update' | 'create' | 'skip'

export interface SyncApplyItem {
  fundCode: string
  fundName: string
  marketValue: number
  pnl: number
  action: SyncAction
  holdingId: number | null
}

export interface SyncApplyResult {
  updated: number
  created: number
  skipped: number
  errors: string[]
}

