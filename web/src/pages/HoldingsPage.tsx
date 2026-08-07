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
  GripVerticalIcon,
  HistoryIcon,
  CameraIcon,
} from 'lucide-react'
import {
  useAccounts,
  useHoldings,
  useHoldingsCurrent,
  useDeleteHolding,
  useFunds,
} from '@/hooks/queries'
import { useAutoRefresh } from '@/hooks/useAutoRefresh'
import { SyncDialog } from '@/components/SyncDialog'
import { RefreshControls } from '@/components/RefreshControls'
import type { Fund, HoldingView } from '@/types/api'
import { Card, CardContent } from '@/components/ui/card'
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
import {
  Popover,
  PopoverContent,
  PopoverTrigger,
} from '@/components/ui/popover'
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { Button } from '@/components/ui/button'
import {
  formatCurrency,
  formatNumber,
  formatPercent,
  colorClass,
} from '@/lib/format'
import { showSuccess, showApiError } from '@/lib/toast'
import { ApiError } from '@/lib/api'
import { useUiStore } from '@/stores/ui'

const HIDDEN = '****'

// 需要隐藏的金额类列
const AMOUNT_KEYS: Set<SortKey> = new Set([
  'currentMarketValue', 'currentCost', 'pnlTotal',
  'pnlToday', 'estimatedPnlToday',
  'weekReturn', 'monthReturn', 'yearReturn',
])

// ============ 列定义 ============

type Row = {
  holdingId: number
  accountId: number
  accountName: string
  fundCode: string
  fundName: string
  latestNav?: number
  latestNavDate?: string
  estimatedPnlToday: number
  estimatedPnlTodayPct: number
  currentMarketValue: number
  pnlTotal: number
  pnlTotalPct: number
  pnlToday: number
  pnlTodayPct: number
  currentShares: number
  currentCost: number
  costPerShare?: number
  portfolioWeight: number
  weekReturn: number
  weekReturnPct: number
  monthReturn: number
  monthReturnPct: number
  yearReturn: number
  yearReturnPct: number
  holdingDays: number
  firstBuyDate: string
}

type SortKey =
  | 'accountName'
  | 'fundCode'
  | 'fundName'
  | 'latestNav'
  | 'estimatedPnlToday'
  | 'estimatedPnlTodayPct'
  | 'currentMarketValue'
  | 'pnlTotal'
  | 'pnlTotalPct'
  | 'pnlToday'
  | 'pnlTodayPct'
  | 'currentShares'
  | 'currentCost'
  | 'costPerShare'
  | 'portfolioWeight'
  | 'weekReturn'
  | 'weekReturnPct'
  | 'monthReturn'
  | 'monthReturnPct'
  | 'yearReturn'
  | 'yearReturnPct'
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
  { key: 'estimatedPnlToday', label: '估算收益', visible: true, sortable: true },
  { key: 'estimatedPnlTodayPct', label: '估算涨幅', visible: true, sortable: true },
  { key: 'currentMarketValue', label: '持有金额', visible: true, sortable: true },
  { key: 'currentCost', label: '持有成本', visible: true, sortable: true },
  { key: 'pnlTotal', label: '持有收益', visible: true, sortable: true },
  { key: 'pnlTotalPct', label: '总涨跌%', visible: true, sortable: true },
  { key: 'pnlToday', label: '今日收益', visible: true, sortable: true },
  { key: 'pnlTodayPct', label: '今日涨幅', visible: false, sortable: true },
  { key: 'portfolioWeight', label: '持仓占比', visible: true, sortable: true },
  { key: 'weekReturn', label: '本周收益', visible: true, sortable: true },
  { key: 'weekReturnPct', label: '本周收益%', visible: false, sortable: true },
  { key: 'monthReturn', label: '本月收益', visible: true, sortable: true },
  { key: 'monthReturnPct', label: '本月收益%', visible: false, sortable: true },
  { key: 'yearReturn', label: '今年收益', visible: false, sortable: true },
  { key: 'yearReturnPct', label: '今年涨幅', visible: true, sortable: true },
  { key: 'currentShares', label: '持有份额', visible: false, sortable: true },
  { key: 'costPerShare', label: '成本单价', visible: false, sortable: true },
  { key: 'holdingDays', label: '持有天数', visible: false, sortable: true },
  { key: 'firstBuyDate', label: '买入日期', visible: false, sortable: true },
]

const COLUMNS_STORAGE_KEY = 'panmemory-columns'

const DEFAULT_ORDER = ALL_COLUMNS.map((c) => c.key as string)
const DEFAULT_VISIBLE = ALL_COLUMNS.filter((c) => c.visible).map(
  (c) => c.key as string,
)

interface ColumnPrefs {
  order: string[]
  visible: string[]
}

function normalizeOrder(order: string[]): string[] {
  // 只保留合法 key，缺失的按默认顺序补到末尾
  const valid = order.filter((k) => DEFAULT_ORDER.includes(k))
  const missing = DEFAULT_ORDER.filter((k) => !valid.includes(k))
  return [...valid, ...missing]
}

function loadColumnPrefs(): ColumnPrefs {
  const fallback = { order: DEFAULT_ORDER, visible: DEFAULT_VISIBLE }
  try {
    const raw = localStorage.getItem(COLUMNS_STORAGE_KEY)
    if (!raw) return fallback
    const parsed = JSON.parse(raw) as unknown
    // 旧格式：可见列 key 数组
    if (Array.isArray(parsed)) {
      const visible = parsed.filter((k) => DEFAULT_ORDER.includes(k as string))
      return visible.length > 0
        ? { order: DEFAULT_ORDER, visible: visible as string[] }
        : fallback
    }
    const p = parsed as Partial<ColumnPrefs>
    if (!Array.isArray(p.order) || !Array.isArray(p.visible)) return fallback
    const visible = p.visible.filter((k) => DEFAULT_ORDER.includes(k))
    return {
      order: normalizeOrder(p.order),
      visible: visible.length > 0 ? visible : DEFAULT_VISIBLE,
    }
  } catch {
    return fallback
  }
}

function saveColumnPrefs(prefs: ColumnPrefs) {
  try {
    localStorage.setItem(COLUMNS_STORAGE_KEY, JSON.stringify(prefs))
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
  const [colPrefs, setColPrefs] = useState<ColumnPrefs>(() => loadColumnPrefs())
  const visibleCols = useMemo(() => new Set(colPrefs.visible), [colPrefs])
  const [dragIndex, setDragIndex] = useState<number | null>(null)
  const [syncOpen, setSyncOpen] = useState(false)
  const { refresh } = useAutoRefresh()

  useEffect(() => {
    saveColumnPrefs(colPrefs)
  }, [colPrefs])

  // 持仓列表
  const holdingsQuery = useHoldings()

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

  // 一次拉全部持仓的派生数据
  const currentQuery = useHoldingsCurrent()
  const viewMap = useMemo(() => {
    const m = new Map<number, HoldingView>()
    ;(currentQuery.data ?? []).forEach((v) => m.set(v.holdingId, v))
    return m
  }, [currentQuery.data])

  // 一次拉全部基金的最新净值
  const fundsQuery = useFunds()
  const fundMap: Record<string, Fund | undefined> = useMemo(() => {
    const m: Record<string, Fund | undefined> = {}
    ;(fundsQuery.data ?? []).forEach((f) => {
      m[f.code] = f
    })
    return m
  }, [fundsQuery.data])

  const deleteHolding = useDeleteHolding()
  const { hideAmounts } = useUiStore()

  // 表头日期：最新估值时间 & 最新净值日期
  const estimationTime = useMemo(() => {
    const times = (fundsQuery.data ?? [])
      .map((f) => f.latestEstimationTime)
      .filter((t): t is string => !!t)
    if (times.length === 0) return undefined
    const latest = times.sort().at(-1)!
    const d = new Date(latest)
    if (d.toDateString() === new Date().toDateString())
      return `${d.getHours().toString().padStart(2, '0')}:${d.getMinutes().toString().padStart(2, '0')} 估值`
    return undefined
  }, [fundsQuery.data])

  const navDateStr = useMemo(() => {
    const dates = (fundsQuery.data ?? [])
      .map((f) => f.latestNavDate)
      .filter((d): d is string => !!d)
    if (dates.length === 0) return undefined
    const latest = dates.sort().at(-1)!
    const d = new Date(latest)
    return `${d.getMonth() + 1}/${d.getDate()}`
  }, [fundsQuery.data])

  // 构建行
  const allRows: Row[] = useMemo(() => {
    const raw = (holdingsQuery.data ?? []).map((h) => {
      const v = viewMap.get(h.id)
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
        latestNavDate: fund?.latestNavDate,
        estimatedPnlToday: v?.estimatedPnlToday ?? 0,
        estimatedPnlTodayPct: v?.estimatedPnlTodayPct ?? 0,
        currentMarketValue: v?.currentMarketValue ?? h.currentMarketValue,
        pnlTotal: v?.pnlTotal ?? h.totalPnl,
        pnlTotalPct: v?.pnlTotalPct ?? 0,
        pnlToday: v?.pnlToday ?? 0,
        pnlTodayPct: v?.pnlTodayPct ?? 0,
        currentShares,
        currentCost,
        costPerShare,
        portfolioWeight: 0,
        weekReturn: v?.weekReturn ?? 0,
        weekReturnPct: v?.weekReturnPct ?? 0,
        monthReturn: v?.monthReturn ?? 0,
        monthReturnPct: v?.monthReturnPct ?? 0,
        yearReturn: v?.yearReturn ?? 0,
        yearReturnPct: v?.yearReturnPct ?? 0,
        holdingDays: v?.holdingDays ?? 0,
        firstBuyDate: h.firstBuyDate,
      }
    })
    const total = raw.reduce((s, r) => s + r.currentMarketValue, 0)
    return raw.map((r) => ({
      ...r,
      portfolioWeight: total > 0 ? r.currentMarketValue / total : 0,
    }))
  }, [holdingsQuery.data, viewMap, fundMap, accountMap])

  // 账户筛选
  const filteredRows = useMemo(() => {
    if (accountFilter === 'all') return allRows
    const id = Number(accountFilter)
    return allRows.filter((r) => r.accountId === id)
  }, [allRows, accountFilter])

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
        case 'currentCost':
          aVal = a.currentCost
          bVal = b.currentCost
          break
        case 'costPerShare':
          aVal = a.costPerShare ?? 0
          bVal = b.costPerShare ?? 0
          break
        case 'portfolioWeight':
          aVal = a.portfolioWeight
          bVal = b.portfolioWeight
          break
        case 'weekReturn':
          aVal = a.weekReturn
          bVal = b.weekReturn
          break
        case 'weekReturnPct':
          aVal = a.weekReturnPct
          bVal = b.weekReturnPct
          break
        case 'monthReturn':
          aVal = a.monthReturn
          bVal = b.monthReturn
          break
        case 'monthReturnPct':
          aVal = a.monthReturnPct
          bVal = b.monthReturnPct
          break
        case 'yearReturn':
          aVal = a.yearReturn
          bVal = b.yearReturn
          break
        case 'yearReturnPct':
          aVal = a.yearReturnPct
          bVal = b.yearReturnPct
          break
        case 'holdingDays':
          aVal = a.holdingDays
          bVal = b.holdingDays
          break
        case 'firstBuyDate':
          aVal = a.firstBuyDate
          bVal = b.firstBuyDate
          break
        case 'estimatedPnlToday':
          aVal = a.estimatedPnlToday
          bVal = b.estimatedPnlToday
          break
        case 'estimatedPnlTodayPct':
          aVal = a.estimatedPnlTodayPct
          bVal = b.estimatedPnlTodayPct
          break
      }
      if (aVal < bVal) return sortDir === 'asc' ? -1 : 1
      if (aVal > bVal) return sortDir === 'asc' ? 1 : -1
      return 0
    })
    return list
  }, [filteredRows, sortKey, sortDir])

  const visibleColumns = useMemo(
    () =>
      colPrefs.order
        .map((k) => ALL_COLUMNS.find((c) => c.key === k))
        .filter((c): c is ColumnConfig => !!c && visibleCols.has(c.key)),
    [colPrefs.order, visibleCols],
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
    setColPrefs((prev) => {
      if (prev.visible.includes(key)) {
        // 至少保留一列
        if (prev.visible.length <= 1) return prev
        return { ...prev, visible: prev.visible.filter((k) => k !== key) }
      }
      return { ...prev, visible: [...prev.visible, key] }
    })
  }

  const moveColumn = (from: number, to: number) => {
    if (from === to) return
    setColPrefs((prev) => {
      const order = [...prev.order]
      const [moved] = order.splice(from, 1)
      order.splice(to, 0, moved)
      return { ...prev, order }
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

  const loading = holdingsQuery.isLoading
  const hasCurrentError =
    currentQuery.isError &&
    !(currentQuery.error instanceof ApiError && currentQuery.error.status === 404)

  return (
    <div className="flex flex-col gap-4">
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
          {/* 刷新控件 */}
          <RefreshControls onRefresh={refresh} />

          {/* 列设置：拖拽排序 + 勾选显示 */}
          <Popover>
            <PopoverTrigger
              render={
                <Button variant="outline" size="sm" />
              }
            >
              <Settings2Icon className="size-4" />
              列设置
            </PopoverTrigger>
            <PopoverContent align="end" className="w-48 p-1">
              {colPrefs.order.map((key, idx) => {
                const col = ALL_COLUMNS.find((c) => c.key === key)
                if (!col) return null
                const checked = visibleCols.has(key)
                return (
                  <div
                    key={key}
                    draggable
                    onDragStart={(e) => {
                      setDragIndex(idx)
                      e.dataTransfer.effectAllowed = 'move'
                    }}
                    onDragOver={(e) => {
                      e.preventDefault()
                      if (dragIndex !== null && dragIndex !== idx) {
                        moveColumn(dragIndex, idx)
                        setDragIndex(idx)
                      }
                    }}
                    onDragEnd={() => setDragIndex(null)}
                    onClick={() => toggleColumn(key)}
                    className={`flex cursor-pointer items-center gap-2 rounded-sm px-2 py-1.5 text-sm hover:bg-accent ${dragIndex === idx ? 'opacity-50' : ''}`}
                  >
                    <GripVerticalIcon className="size-3.5 cursor-grab text-muted-foreground" />
                    <span
                      className="flex size-4 items-center justify-center rounded-sm border"
                      data-checked={checked}
                    >
                      {checked && <CheckIcon className="size-3" />}
                    </span>
                    {col.label}
                  </div>
                )
              })}
            </PopoverContent>
          </Popover>

          <Button variant="outline" onClick={() => setSyncOpen(true)}>
            <CameraIcon className="size-4" />
            截图同步
          </Button>

          <Button variant="outline" onClick={() => navigate('/transactions')}>
            <HistoryIcon className="size-4" />
            交易记录
          </Button>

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
                  {visibleColumns.map((c) => {
                    let subtitle: string | undefined
                    if (c.key === 'pnlToday' || c.key === 'pnlTodayPct') subtitle = navDateStr
                    else if (c.key === 'estimatedPnlToday' || c.key === 'estimatedPnlTodayPct') subtitle = estimationTime
                    else if (c.key === 'latestNav') subtitle = navDateStr
                    return (
                      <SortableHead
                        key={c.key}
                        label={c.label}
                        subtitle={subtitle}
                        active={sortKey === c.key}
                        dir={sortDir}
                        onClick={() => toggleSort(c.key)}
                      />
                    )
                  })}
                  <TableHead className="text-right">操作</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {rows.map((r) => (
                  <TableRow key={r.holdingId}>
                    {visibleColumns.map((c) => (
                      <TableCell key={c.key}>
                        {renderCell(c.key, r, hideAmounts)}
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
                                `/holdings/${r.holdingId}/transactions`,
                              )
                            }
                          >
                            <HistoryIcon className="size-4" />
                            交易记录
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
                              const navIsToday =
                                r.latestNavDate != null &&
                                new Date(r.latestNavDate).toDateString() === new Date().toDateString()
                              alert(
                                [
                                  `账户：${r.accountName}`,
                                  `基金：${r.fundName} (${r.fundCode})`,
                                  `最新净值：${r.latestNav != null ? formatNumber(r.latestNav, 4) : '—'}`,
                                  `持有金额：${hideAmounts ? HIDDEN : formatCurrency(r.currentMarketValue)}`,
                                  `持有份额：${formatNumber(r.currentShares, 2)}`,
                                  `当前成本：${hideAmounts ? HIDDEN : formatCurrency(r.currentCost)}`,
                                  `成本单价：${r.costPerShare != null ? formatNumber(r.costPerShare, 4) : '—'}`,
                                  `今日收益：${navIsToday ? `${hideAmounts ? HIDDEN : formatCurrency(r.pnlToday)} (今日涨幅：${formatPercent(r.pnlTodayPct)})` : '—'}`,
                                  `本周收益：${hideAmounts ? HIDDEN : formatCurrency(r.weekReturn)} (${formatPercent(r.weekReturnPct)})`,
                                  `本月收益：${hideAmounts ? HIDDEN : formatCurrency(r.monthReturn)} (${formatPercent(r.monthReturnPct)})`,
                                  `今年涨幅：${formatPercent(r.yearReturnPct)}`,
                                  `累计盈亏：${hideAmounts ? HIDDEN : formatCurrency(r.pnlTotal)} (${formatPercent(r.pnlTotalPct)})`,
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

      <SyncDialog
        open={syncOpen}
        onOpenChange={setSyncOpen}
        defaultAccountId={accountFilter}
      />
    </div>
  )
}

function renderCell(key: SortKey, r: Row, hideAmounts: boolean) {
  const hide = hideAmounts && AMOUNT_KEYS.has(key)
  const amt = (v: number) => (hide ? HIDDEN : formatCurrency(v))
  const cls = (v: number) => (hide ? '' : colorClass(v))
  // 今日收益仅当净值日期为今天时才显示
  const isToday =
    r.latestNavDate != null &&
    new Date(r.latestNavDate).toDateString() === new Date().toDateString()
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
      return amt(r.currentMarketValue)
    case 'pnlTotal':
      return (
        <span className={cls(r.pnlTotal)}>
          {amt(r.pnlTotal)}
        </span>
      )
    case 'pnlTotalPct':
      return (
        <span className={colorClass(r.pnlTotalPct)}>
          {formatPercent(r.pnlTotalPct)}
        </span>
      )
    case 'pnlToday':
      if (!isToday) return '—'
      return (
        <span className={cls(r.pnlToday)}>
          {amt(r.pnlToday)}
        </span>
      )
    case 'pnlTodayPct':
      if (!isToday) return '—'
      return (
        <span className={colorClass(r.pnlTodayPct)}>
          {formatPercent(r.pnlTodayPct)}
        </span>
      )
    case 'currentShares':
      return formatNumber(r.currentShares, 2)
    case 'currentCost':
      return amt(r.currentCost)
    case 'costPerShare':
      return r.costPerShare != null ? formatNumber(r.costPerShare, 4) : '—'
    case 'portfolioWeight':
      return formatPercent(r.portfolioWeight)
    case 'weekReturn':
      return (
        <span className={cls(r.weekReturn)}>
          {amt(r.weekReturn)}
        </span>
      )
    case 'weekReturnPct':
      return (
        <span className={colorClass(r.weekReturnPct)}>
          {formatPercent(r.weekReturnPct)}
        </span>
      )
    case 'monthReturn':
      return (
        <span className={cls(r.monthReturn)}>
          {amt(r.monthReturn)}
        </span>
      )
    case 'monthReturnPct':
      return (
        <span className={colorClass(r.monthReturnPct)}>
          {formatPercent(r.monthReturnPct)}
        </span>
      )
    case 'yearReturn':
      return (
        <span className={cls(r.yearReturn)}>
          {amt(r.yearReturn)}
        </span>
      )
    case 'yearReturnPct':
      return (
        <span className={colorClass(r.yearReturnPct)}>
          {formatPercent(r.yearReturnPct)}
        </span>
      )
    case 'estimatedPnlToday':
      return (
        <span className={cls(r.estimatedPnlToday)}>
          {amt(r.estimatedPnlToday)}
        </span>
      )
    case 'estimatedPnlTodayPct':
      return (
        <span className={colorClass(r.estimatedPnlTodayPct)}>
          {formatPercent(r.estimatedPnlTodayPct)}
        </span>
      )
  }
}

function SortableHead({
  label,
  subtitle,
  active,
  dir,
  onClick,
}: {
  label: string
  subtitle?: string
  active: boolean
  dir: SortDir
  onClick: () => void
}) {
  return (
    <TableHead>
      <button
        onClick={onClick}
        className="inline-flex flex-col items-start gap-0 hover:text-primary"
      >
        <span className="inline-flex items-center gap-1">
          {label}
          {active &&
            (dir === 'asc' ? (
              <ChevronUpIcon className="size-3" />
            ) : (
              <ChevronDownIcon className="size-3" />
            ))}
        </span>
        {subtitle && (
          <span className="text-[10px] font-normal text-muted-foreground">
            {subtitle}
          </span>
        )}
      </button>
    </TableHead>
  )
}
