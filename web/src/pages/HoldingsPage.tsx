import { useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import {
  ChevronDownIcon,
  ChevronUpIcon,
  PlusIcon,
  PencilIcon,
  PlusCircleIcon,
  Trash2Icon,
  InfoIcon,
  Settings2Icon,
  CheckIcon,
} from 'lucide-react'
import {
  useAccounts,
  useHoldings,
  useHoldingsCurrent,
  useUnreadAlerts,
  useMarkAlertRead,
  useDeleteHolding,
  useFunds,
} from '@/hooks/queries'
import type { Fund, HoldingView } from '@/types/api'
import {
  Card,
  CardContent,
  CardHeader,
  CardTitle,
} from '@/components/ui/card'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { Button } from '@/components/ui/button'
import { Badge } from '@/components/ui/badge'
import {
  formatCurrency,
  formatNumber,
  formatPercent,
  colorClass,
} from '@/lib/format'
import { showSuccess, showApiError } from '@/lib/toast'
import { ApiError } from '@/lib/api'

// ============ 列定义 ============

type Row = {
  holdingId: number
  accountId: number
  accountName: string
  fundCode: string
  fundName: string
  latestNav?: number
  currentMarketValue: number
  pnlTotal: number
  pnlTotalPct: number
  pnlToday: number
  pnlTodayPct: number
  currentShares: number
  currentCost: number
  costPerShare?: number
  holdingDays: number
  firstBuyDate: string
}

type SortKey =
  | 'accountName'
  | 'fundCode'
  | 'fundName'
  | 'latestNav'
  | 'currentMarketValue'
  | 'pnlTotal'
  | 'pnlTotalPct'
  | 'pnlToday'
  | 'pnlTodayPct'
  | 'currentShares'
  | 'costPerShare'
  | 'holdingDays'
  | 'firstBuyDate'

type SortDir = 'asc' | 'desc'

interface ColumnConfig {
  key: Exclude<SortKey, never>
  label: string
  visible: boolean
  sortable: boolean
}

// 所有可选列（顺序即展示顺序）
const ALL_COLUMNS: ColumnConfig[] = [
  { key: 'accountName', label: '账户', visible: true, sortable: true },
  { key: 'fundCode', label: '基金代码', visible: true, sortable: true },
  { key: 'fundName', label: '基金名称', visible: true, sortable: true },
  { key: 'latestNav', label: '最新净值', visible: true, sortable: true },
  { key: 'currentMarketValue', label: '持有金额', visible: true, sortable: true },
  { key: 'pnlTotal', label: '持有收益', visible: true, sortable: true },
  { key: 'pnlTotalPct', label: '总涨跌%', visible: true, sortable: true },
  { key: 'pnlToday', label: '今日涨跌', visible: true, sortable: true },
  { key: 'pnlTodayPct', label: '今日涨跌%', visible: false, sortable: true },
  { key: 'currentShares', label: '持有份额', visible: false, sortable: true },
  { key: 'costPerShare', label: '成本单价', visible: false, sortable: true },
  { key: 'holdingDays', label: '持有天数', visible: false, sortable: true },
  { key: 'firstBuyDate', label: '买入日期', visible: false, sortable: true },
]

const COLUMNS_STORAGE_KEY = 'panmemory-columns'

function loadVisibleColumns(): Set<string> {
  try {
    const raw = localStorage.getItem(COLUMNS_STORAGE_KEY)
    if (!raw) {
      return new Set(ALL_COLUMNS.filter((c) => c.visible).map((c) => c.key))
    }
    const parsed = JSON.parse(raw) as string[]
    if (!Array.isArray(parsed)) {
      return new Set(ALL_COLUMNS.filter((c) => c.visible).map((c) => c.key))
    }
    // 过滤合法 key
    const valid = parsed.filter((k) =>
      ALL_COLUMNS.some((c) => c.key === k),
    )
    if (valid.length === 0) {
      return new Set(ALL_COLUMNS.filter((c) => c.visible).map((c) => c.key))
    }
    return new Set(valid)
  } catch {
    return new Set(ALL_COLUMNS.filter((c) => c.visible).map((c) => c.key))
  }
}

function saveVisibleColumns(set: Set<string>) {
  try {
    localStorage.setItem(
      COLUMNS_STORAGE_KEY,
      JSON.stringify(Array.from(set)),
    )
  } catch {
    // ignore
  }
}

// ============ 页面 ============

export function HoldingsPage() {
  const navigate = useNavigate()
  const [sortKey, setSortKey] = useState<SortKey>('currentMarketValue')
  const [sortDir, setSortDir] = useState<SortDir>('desc')
  const [accountFilter, setAccountFilter] = useState<string>('all')
  const [visibleCols, setVisibleCols] = useState<Set<string>>(() =>
    loadVisibleColumns(),
  )

  useEffect(() => {
    saveVisibleColumns(visibleCols)
  }, [visibleCols])

  // 持仓列表
  const holdingsQuery = useHoldings()
  const holdings = holdingsQuery.data ?? []
  const holdingIds = useMemo(
    () => holdings.map((h) => h.id),
    [holdingsQuery.data],
  )

  // 账户
  const accountsQuery = useAccounts()
  const accounts = accountsQuery.data ?? []
  const accountMap = useMemo(() => {
    const m: Record<number, string> = {}
    accounts.forEach((a) => {
      m[a.id] = a.name
    })
    return m
  }, [accounts])

  // 批量拉每个持仓的派生数据
  const currentQueries = useHoldingsCurrent(holdingIds)
  const currentViews: (HoldingView | undefined)[] = currentQueries.map(
    (q) => q.data,
  )

  // 批量拉每个基金的最新净值
  const fundCodes = useMemo(
    () => Array.from(new Set(holdings.map((h) => h.fundCode))),
    [holdingsQuery.data],
  )
  const fundQueries = useFunds(fundCodes)
  const fundMap: Record<string, Fund | undefined> = useMemo(() => {
    const m: Record<string, Fund | undefined> = {}
    fundCodes.forEach((code, idx) => {
      m[code] = fundQueries[idx]?.data
    })
    return m
  }, [fundCodes, fundQueries])

  // Alert
  const alertsQuery = useUnreadAlerts()
  const markRead = useMarkAlertRead()
  const deleteHolding = useDeleteHolding()

  // 构建行
  const allRows: Row[] = useMemo(() => {
    return (holdingsQuery.data ?? []).map((h, idx) => {
      const v = currentViews[idx]
      const fund = fundMap[h.fundCode]
      const currentShares = v?.currentShares ?? 0
      const currentCost = v?.currentCost ?? 0
      const costPerShare =
        currentShares > 0 ? currentCost / currentShares : undefined
      return {
        holdingId: h.id,
        accountId: h.accountId,
        accountName: v?.accountName ?? accountMap[h.accountId] ?? '—',
        fundCode: h.fundCode,
        fundName: v?.fundName ?? h.fundCode,
        latestNav: fund?.latestNav,
        currentMarketValue: v?.currentMarketValue ?? h.currentMarketValue,
        pnlTotal: v?.pnlTotal ?? h.totalPnl,
        pnlTotalPct: v?.pnlTotalPct ?? 0,
        pnlToday: v?.pnlToday ?? 0,
        pnlTodayPct: v?.pnlTodayPct ?? 0,
        currentShares,
        currentCost,
        costPerShare,
        holdingDays: v?.holdingDays ?? 0,
        firstBuyDate: h.firstBuyDate,
      }
    })
  }, [holdingsQuery.data, currentViews, fundMap, accountMap])

  // 账户筛选
  const filteredRows = useMemo(() => {
    if (accountFilter === 'all') return allRows
    const id = Number(accountFilter)
    return allRows.filter((r) => r.accountId === id)
  }, [allRows, accountFilter])

  // 聚合指标（基于筛选后的行）
  const summary = useMemo(() => {
    let pnlToday = 0
    let pnlTotal = 0
    let currentMarketValue = 0
    for (const r of filteredRows) {
      pnlToday += r.pnlToday ?? 0
      pnlTotal += r.pnlTotal ?? 0
      currentMarketValue += r.currentMarketValue ?? 0
    }
    const yesterdayMarketValue = currentMarketValue - pnlToday
    const pnlTodayPct =
      yesterdayMarketValue > 0 ? pnlToday / yesterdayMarketValue : 0
    return {
      currentMarketValue,
      pnlTotal,
      pnlToday,
      pnlTodayPct,
    }
  }, [filteredRows])

  // 排序
  const rows = useMemo(() => {
    const list = [...filteredRows]
    list.sort((a, b) => {
      let aVal: string | number = ''
      let bVal: string | number = ''
      switch (sortKey) {
        case 'accountName':
          aVal = a.accountName
          bVal = b.accountName
          break
        case 'fundCode':
          aVal = a.fundCode
          bVal = b.fundCode
          break
        case 'fundName':
          aVal = a.fundName
          bVal = b.fundName
          break
        case 'latestNav':
          aVal = a.latestNav ?? 0
          bVal = b.latestNav ?? 0
          break
        case 'currentMarketValue':
          aVal = a.currentMarketValue
          bVal = b.currentMarketValue
          break
        case 'pnlTotal':
          aVal = a.pnlTotal
          bVal = b.pnlTotal
          break
        case 'pnlTotalPct':
          aVal = a.pnlTotalPct
          bVal = b.pnlTotalPct
          break
        case 'pnlToday':
          aVal = a.pnlToday
          bVal = b.pnlToday
          break
        case 'pnlTodayPct':
          aVal = a.pnlTodayPct
          bVal = b.pnlTodayPct
          break
        case 'currentShares':
          aVal = a.currentShares
          bVal = b.currentShares
          break
        case 'costPerShare':
          aVal = a.costPerShare ?? 0
          bVal = b.costPerShare ?? 0
          break
        case 'holdingDays':
          aVal = a.holdingDays
          bVal = b.holdingDays
          break
        case 'firstBuyDate':
          aVal = a.firstBuyDate
          bVal = b.firstBuyDate
          break
      }
      if (aVal < bVal) return sortDir === 'asc' ? -1 : 1
      if (aVal > bVal) return sortDir === 'asc' ? 1 : -1
      return 0
    })
    return list
  }, [filteredRows, sortKey, sortDir])

  const visibleColumns = useMemo(
    () => ALL_COLUMNS.filter((c) => visibleCols.has(c.key)),
    [visibleCols],
  )

  const toggleSort = (key: SortKey) => {
    if (sortKey === key) {
      setSortDir(sortDir === 'asc' ? 'desc' : 'asc')
    } else {
      setSortKey(key)
      setSortDir('desc')
    }
  }

  const toggleColumn = (key: string) => {
    setVisibleCols((prev) => {
      const next = new Set(prev)
      if (next.has(key)) {
        // 至少保留一列
        if (next.size > 1) next.delete(key)
      } else {
        next.add(key)
      }
      return next
    })
  }

  const handleDelete = async (id: number) => {
    if (!confirm('确认删除此持仓？关联的交易流水也会被删除。')) return
    try {
      await deleteHolding.mutateAsync(id)
      showSuccess('持仓已删除')
    } catch (err) {
      showApiError(err, '删除失败')
    }
  }

  const handleMarkAlertRead = async (id: number) => {
    try {
      await markRead.mutateAsync(id)
    } catch (err) {
      showApiError(err, '标记已读失败')
    }
  }

  const loading = holdingsQuery.isLoading
  const hasCurrentError = currentQueries.some(
    (q) => q.isError && !(q.error instanceof ApiError && q.error.status === 404),
  )

  const alertList = alertsQuery.data ?? []

  return (
    <div className="flex flex-col gap-4">
      {/* Alert banner */}
      {alertList.length > 0 && (
        <div className="flex flex-col gap-2">
          {alertList.slice(0, 5).map((a) => (
            <div
              key={a.id}
              className="flex items-center gap-3 rounded-lg border border-yellow-500/30 bg-yellow-500/10 px-3 py-2 text-sm"
            >
              <Badge
                variant={a.type === 'Topup' ? 'destructive' : 'secondary'}
              >
                {a.type === 'Topup' ? '补仓提示' : '止盈提示'}
              </Badge>
              <span className="flex-1">
                持仓 #{a.holdingId}：当前 {formatCurrency(a.currentValue)}，
                阈值 {formatCurrency(a.threshold)}，偏离{' '}
                {formatPercent(a.deviationPct)}
              </span>
              <button
                onClick={() => handleMarkAlertRead(a.id)}
                className="text-xs text-muted-foreground hover:text-foreground"
              >
                标记已读
              </button>
            </div>
          ))}
        </div>
      )}

      {/* 4 指标卡片 */}
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <Card>
          <CardHeader>
            <CardTitle className="text-sm text-muted-foreground">
              总市值
            </CardTitle>
          </CardHeader>
          <CardContent>
            <div className="text-xl font-semibold">
              {formatCurrency(summary.currentMarketValue)}
            </div>
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <CardTitle className="text-sm text-muted-foreground">
              总收益
            </CardTitle>
          </CardHeader>
          <CardContent>
            <div className={`text-xl font-semibold ${colorClass(summary.pnlTotal)}`}>
              {formatCurrency(summary.pnlTotal)}
            </div>
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <CardTitle className="text-sm text-muted-foreground">
              今日盈亏
            </CardTitle>
          </CardHeader>
          <CardContent>
            <div className={`text-xl font-semibold ${colorClass(summary.pnlToday)}`}>
              {formatCurrency(summary.pnlToday)}
            </div>
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <CardTitle className="text-sm text-muted-foreground">
              今日盈亏%
            </CardTitle>
          </CardHeader>
          <CardContent>
            <div
              className={`text-xl font-semibold ${colorClass(summary.pnlTodayPct)}`}
            >
              {formatPercent(summary.pnlTodayPct)}
            </div>
          </CardContent>
        </Card>
      </div>

      {/* 工具栏 */}
      <div className="flex flex-wrap items-center gap-2">
        {/* 账户 Tab 切换 */}
        <Tabs
          value={accountFilter}
          onValueChange={(v) => setAccountFilter(v as string)}
        >
          <TabsList>
            <TabsTrigger value="all">全部</TabsTrigger>
            {accounts.map((a) => (
              <TabsTrigger key={a.id} value={String(a.id)}>
                {a.name}
              </TabsTrigger>
            ))}
          </TabsList>
        </Tabs>

        <div className="ml-auto flex items-center gap-2">
          {/* 列设置 */}
          <DropdownMenu>
            <DropdownMenuTrigger
              render={
                <Button variant="outline" size="sm" />
              }
            >
              <Settings2Icon className="size-4" />
              列设置
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end" className="w-44">
              {ALL_COLUMNS.map((c) => {
                const checked = visibleCols.has(c.key)
                return (
                  <DropdownMenuItem
                    key={c.key}
                    onClick={() => toggleColumn(c.key)}
                  >
                    <span
                      className="flex size-4 items-center justify-center rounded-sm border"
                      data-checked={checked}
                    >
                      {checked && <CheckIcon className="size-3" />}
                    </span>
                    {c.label}
                  </DropdownMenuItem>
                )
              })}
            </DropdownMenuContent>
          </DropdownMenu>

          <Button
            onClick={() =>
              navigate(
                accountFilter !== 'all'
                  ? `/holdings/new?accountId=${accountFilter}`
                  : '/holdings/new',
              )
            }
          >
            <PlusIcon className="size-4" />
            新增持仓
          </Button>
        </div>
      </div>

      {/* 表格 */}
      <Card>
        <CardContent className="p-0">
          {loading ? (
            <div className="p-8 text-center text-sm text-muted-foreground">
              加载中…
            </div>
          ) : rows.length === 0 ? (
            <div className="p-8 text-center text-sm text-muted-foreground">
              暂无持仓
            </div>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  {visibleColumns.map((c) => (
                    <SortableHead
                      key={c.key}
                      label={c.label}
                      active={sortKey === c.key}
                      dir={sortDir}
                      onClick={() => toggleSort(c.key)}
                    />
                  ))}
                  <TableHead className="text-right">操作</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {rows.map((r) => (
                  <TableRow key={r.holdingId}>
                    {visibleColumns.map((c) => (
                      <TableCell key={c.key}>
                        {renderCell(c.key, r)}
                      </TableCell>
                    ))}
                    <TableCell className="text-right">
                      <DropdownMenu>
                        <DropdownMenuTrigger
                          render={
                            <Button variant="ghost" size="icon-sm" />
                          }
                        >
                          <InfoIcon className="size-4" />
                        </DropdownMenuTrigger>
                        <DropdownMenuContent align="end">
                          <DropdownMenuItem
                            onClick={() =>
                              navigate(`/holdings/${r.holdingId}/edit`)
                            }
                          >
                            <PencilIcon className="size-4" />
                            编辑
                          </DropdownMenuItem>
                          <DropdownMenuItem
                            onClick={() =>
                              navigate(
                                `/holdings/${r.holdingId}/transactions/new`,
                              )
                            }
                          >
                            <PlusCircleIcon className="size-4" />
                            录入交易
                          </DropdownMenuItem>
                          <DropdownMenuItem
                            onClick={() => {
                              alert(
                                [
                                  `账户：${r.accountName}`,
                                  `基金：${r.fundName} (${r.fundCode})`,
                                  `最新净值：${r.latestNav != null ? formatNumber(r.latestNav, 4) : '—'}`,
                                  `持有金额：${formatCurrency(r.currentMarketValue)}`,
                                  `持有份额：${formatNumber(r.currentShares, 2)}`,
                                  `当前成本：${formatCurrency(r.currentCost)}`,
                                  `成本单价：${r.costPerShare != null ? formatNumber(r.costPerShare, 4) : '—'}`,
                                  `今日盈亏：${formatCurrency(r.pnlToday)} (${formatPercent(r.pnlTodayPct)})`,
                                  `累计盈亏：${formatCurrency(r.pnlTotal)} (${formatPercent(r.pnlTotalPct)})`,
                                  `买入日期：${r.firstBuyDate}`,
                                  `持有天数：${r.holdingDays}`,
                                ].join('\n'),
                              )
                            }}
                          >
                            <InfoIcon className="size-4" />
                            详情
                          </DropdownMenuItem>
                          <DropdownMenuSeparator />
                          <DropdownMenuItem
                            variant="destructive"
                            onClick={() => handleDelete(r.holdingId)}
                          >
                            <Trash2Icon className="size-4" />
                            删除
                          </DropdownMenuItem>
                        </DropdownMenuContent>
                      </DropdownMenu>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
          {hasCurrentError && (
            <div className="border-t px-3 py-2 text-xs text-yellow-700">
              部分持仓的派生数据加载失败，可能是基金净值尚未抓取
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  )
}

function renderCell(key: SortKey, r: Row) {
  switch (key) {
    case 'accountName':
      return <span className="text-xs">{r.accountName}</span>
    case 'fundCode':
      return <span className="font-mono text-xs">{r.fundCode}</span>
    case 'fundName':
      return r.fundName
    case 'latestNav':
      return r.latestNav != null ? formatNumber(r.latestNav, 4) : '—'
    case 'currentMarketValue':
      return formatCurrency(r.currentMarketValue)
    case 'pnlTotal':
      return (
        <span className={colorClass(r.pnlTotal)}>
          {formatCurrency(r.pnlTotal)}
        </span>
      )
    case 'pnlTotalPct':
      return (
        <span className={colorClass(r.pnlTotalPct)}>
          {formatPercent(r.pnlTotalPct)}
        </span>
      )
    case 'pnlToday':
      return (
        <span className={colorClass(r.pnlToday)}>
          {formatCurrency(r.pnlToday)}
        </span>
      )
    case 'pnlTodayPct':
      return (
        <span className={colorClass(r.pnlTodayPct)}>
          {formatPercent(r.pnlTodayPct)}
        </span>
      )
    case 'currentShares':
      return formatNumber(r.currentShares, 2)
    case 'costPerShare':
      return r.costPerShare != null ? formatNumber(r.costPerShare, 4) : '—'
    case 'holdingDays':
      return r.holdingDays
    case 'firstBuyDate':
      return r.firstBuyDate
  }
}

function SortableHead({
  label,
  active,
  dir,
  onClick,
}: {
  label: string
  active: boolean
  dir: SortDir
  onClick: () => void
}) {
  return (
    <TableHead>
      <button
        onClick={onClick}
        className="inline-flex items-center gap-1 hover:text-primary"
      >
        {label}
        {active &&
          (dir === 'asc' ? (
            <ChevronUpIcon className="size-3" />
          ) : (
            <ChevronDownIcon className="size-3" />
          ))}
      </button>
    </TableHead>
  )
}
