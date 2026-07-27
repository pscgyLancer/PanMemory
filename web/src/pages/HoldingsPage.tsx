import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import {
  ChevronDownIcon,
  ChevronUpIcon,
  PlusIcon,
  PencilIcon,
  PlusCircleIcon,
  Trash2Icon,
  InfoIcon,
} from 'lucide-react'
import {
  useAccounts,
  useHoldings,
  useHoldingsCurrent,
  usePortfolios,
  useUnreadAlerts,
  useMarkAlertRead,
  useDeleteHolding,
} from '@/hooks/queries'
import type { HoldingView } from '@/types/api'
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
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Button } from '@/components/ui/button'
import { Badge } from '@/components/ui/badge'
import {
  formatCurrency,
  formatNumber,
  formatPercent,
  colorClass,
} from '@/lib/format'
import { showSuccess, showApiError, showError } from '@/lib/toast'
import { ApiError } from '@/lib/api'

type SortKey =
  | 'fundName'
  | 'fundCode'
  | 'target'
  | 'currentMarketValue'
  | 'yesterdayMarketValue'
  | 'currentShares'
  | 'pnlTodayPct'
  | 'firstBuyDate'
  | 'holdingDays'
  | 'latestTransactionDate'
  | 'transactionCount'

type SortDir = 'asc' | 'desc'

export function HoldingsPage() {
  const navigate = useNavigate()
  const [accountId, setAccountId] = useState<string>('all')
  const [portfolioId, setPortfolioId] = useState<string>('all')
  const [sortKey, setSortKey] = useState<SortKey>('currentMarketValue')
  const [sortDir, setSortDir] = useState<SortDir>('desc')

  // 账户 / 组合
  const accountsQuery = useAccounts()
  const portfoliosQuery = usePortfolios(
    accountId !== 'all' ? Number(accountId) : undefined,
  )

  // 持仓列表（按 portfolio 筛选）
  const holdingsQuery = useHoldings(
    portfolioId !== 'all' ? Number(portfolioId) : undefined,
  )
  const holdings = holdingsQuery.data ?? []
  const holdingIds = useMemo(
    () => holdings.map((h) => h.id),
    [holdingsQuery.data],
  )

  // 批量拉每个持仓的派生数据
  const currentQueries = useHoldingsCurrent(holdingIds)
  const currentViews: (HoldingView | undefined)[] = currentQueries.map(
    (q) => q.data,
  )

  // Alert
  const alertsQuery = useUnreadAlerts()
  const markRead = useMarkAlertRead()
  const deleteHolding = useDeleteHolding()

  // 聚合指标
  const summary = useMemo(() => {
    let pnlToday = 0
    let pnlTotal = 0
    let yesterdayMarketValue = 0
    let currentMarketValue = 0
    for (const v of currentViews) {
      if (!v) continue
      pnlToday += v.pnlToday ?? 0
      pnlTotal += v.pnlTotal ?? 0
      currentMarketValue += v.currentMarketValue ?? 0
      yesterdayMarketValue += v.currentMarketValue - (v.pnlToday ?? 0)
    }
    const pnlTodayPct =
      yesterdayMarketValue > 0 ? pnlToday / yesterdayMarketValue : 0
    const pnlTotalPct =
      currentMarketValue - pnlTotal > 0
        ? pnlTotal / (currentMarketValue - pnlTotal)
        : 0
    return {
      pnlToday,
      pnlTodayPct,
      pnlTotal,
      pnlTotalPct,
    }
  }, [currentViews])

  const rows = useMemo(() => {
    const list = (holdingsQuery.data ?? []).map((h, idx) => {
      const v = currentViews[idx]
      const yesterdayMarketValue = v
        ? v.currentMarketValue - v.pnlToday
        : undefined
      return {
        holding: h,
        view: v,
        yesterdayMarketValue,
      }
    })

    list.sort((a, b) => {
      const aV = a.view
      const bV = b.view
      let aVal: string | number = ''
      let bVal: string | number = ''
      switch (sortKey) {
        case 'fundName':
          aVal = aV?.fundName ?? ''
          bVal = bV?.fundName ?? ''
          break
        case 'fundCode':
          aVal = a.holding.fundCode
          bVal = b.holding.fundCode
          break
        case 'target':
          aVal = a.holding.targetMarketValue
          bVal = b.holding.targetMarketValue
          break
        case 'currentMarketValue':
          aVal = aV?.currentMarketValue ?? 0
          bVal = bV?.currentMarketValue ?? 0
          break
        case 'yesterdayMarketValue':
          aVal = a.yesterdayMarketValue ?? 0
          bVal = b.yesterdayMarketValue ?? 0
          break
        case 'currentShares':
          aVal = aV?.currentShares ?? 0
          bVal = bV?.currentShares ?? 0
          break
        case 'pnlTodayPct':
          aVal = aV?.pnlTodayPct ?? 0
          bVal = bV?.pnlTodayPct ?? 0
          break
        case 'firstBuyDate':
          aVal = a.holding.firstBuyDate
          bVal = b.holding.firstBuyDate
          break
        case 'holdingDays':
          aVal = aV?.holdingDays ?? 0
          bVal = bV?.holdingDays ?? 0
          break
        case 'latestTransactionDate':
          aVal = aV?.latestTransactionDate ?? ''
          bVal = bV?.latestTransactionDate ?? ''
          break
        case 'transactionCount':
          aVal = aV?.transactionCount ?? 0
          bVal = bV?.transactionCount ?? 0
          break
      }
      if (aVal < bVal) return sortDir === 'asc' ? -1 : 1
      if (aVal > bVal) return sortDir === 'asc' ? 1 : -1
      return 0
    })
    return list
  }, [holdingsQuery.data, currentViews, sortKey, sortDir])

  const toggleSort = (key: SortKey) => {
    if (sortKey === key) {
      setSortDir(sortDir === 'asc' ? 'desc' : 'asc')
    } else {
      setSortKey(key)
      setSortDir('desc')
    }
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

  const loading =
    holdingsQuery.isLoading || accountsQuery.isLoading || portfoliosQuery.isLoading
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
              当日盈亏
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
              当日涨幅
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
        <Card>
          <CardHeader>
            <CardTitle className="text-sm text-muted-foreground">
              累计盈亏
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
              累计涨幅
            </CardTitle>
          </CardHeader>
          <CardContent>
            <div
              className={`text-xl font-semibold ${colorClass(summary.pnlTotalPct)}`}
            >
              {formatPercent(summary.pnlTotalPct)}
            </div>
          </CardContent>
        </Card>
      </div>

      {/* 工具栏 */}
      <div className="flex flex-wrap items-center gap-2">
        <Select
          value={accountId}
          onValueChange={(v) => {
            setAccountId(String(v))
            setPortfolioId('all')
          }}
        >
          <SelectTrigger className="w-[160px]">
            <SelectValue placeholder="账户" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">全部账户</SelectItem>
            {(accountsQuery.data ?? []).map((a) => (
              <SelectItem key={a.id} value={String(a.id)}>
                {a.name}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        <Select
          value={portfolioId}
          onValueChange={(v) => setPortfolioId(String(v))}
        >
          <SelectTrigger className="w-[160px]">
            <SelectValue placeholder="组合" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">全部组合</SelectItem>
            {(portfoliosQuery.data ?? []).map((p) => (
              <SelectItem key={p.id} value={String(p.id)}>
                {p.name}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        <div className="ml-auto flex items-center gap-2">
          <Button onClick={() => navigate('/holdings/new')}>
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
                  <SortableHead
                    label="基金名称"
                    active={sortKey === 'fundName'}
                    dir={sortDir}
                    onClick={() => toggleSort('fundName')}
                  />
                  <SortableHead
                    label="基金代码"
                    active={sortKey === 'fundCode'}
                    dir={sortDir}
                    onClick={() => toggleSort('fundCode')}
                  />
                  <SortableHead
                    label="底仓(元)"
                    active={sortKey === 'target'}
                    dir={sortDir}
                    onClick={() => toggleSort('target')}
                  />
                  <SortableHead
                    label="当前持有(元)"
                    active={sortKey === 'currentMarketValue'}
                    dir={sortDir}
                    onClick={() => toggleSort('currentMarketValue')}
                  />
                  <SortableHead
                    label="昨日持有(元)"
                    active={sortKey === 'yesterdayMarketValue'}
                    dir={sortDir}
                    onClick={() => toggleSort('yesterdayMarketValue')}
                  />
                  <SortableHead
                    label="持有份额"
                    active={sortKey === 'currentShares'}
                    dir={sortDir}
                    onClick={() => toggleSort('currentShares')}
                  />
                  <SortableHead
                    label="昨日涨跌"
                    active={sortKey === 'pnlTodayPct'}
                    dir={sortDir}
                    onClick={() => toggleSort('pnlTodayPct')}
                  />
                  <SortableHead
                    label="买入日期"
                    active={sortKey === 'firstBuyDate'}
                    dir={sortDir}
                    onClick={() => toggleSort('firstBuyDate')}
                  />
                  <SortableHead
                    label="持有天数"
                    active={sortKey === 'holdingDays'}
                    dir={sortDir}
                    onClick={() => toggleSort('holdingDays')}
                  />
                  <SortableHead
                    label="最近操作"
                    active={sortKey === 'latestTransactionDate'}
                    dir={sortDir}
                    onClick={() => toggleSort('latestTransactionDate')}
                  />
                  <SortableHead
                    label="操作次数"
                    active={sortKey === 'transactionCount'}
                    dir={sortDir}
                    onClick={() => toggleSort('transactionCount')}
                  />
                  <TableHead className="text-right">操作</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {rows.map(({ holding, view }) => (
                  <TableRow key={holding.id}>
                    <TableCell>{view?.fundName ?? holding.fundCode}</TableCell>
                    <TableCell className="font-mono text-xs">
                      {holding.fundCode}
                    </TableCell>
                    <TableCell>
                      {formatCurrency(holding.targetMarketValue)}
                    </TableCell>
                    <TableCell>
                      {view ? formatCurrency(view.currentMarketValue) : '—'}
                    </TableCell>
                    <TableCell>
                      {view
                        ? formatCurrency(
                            view.currentMarketValue - view.pnlToday,
                          )
                        : '—'}
                    </TableCell>
                    <TableCell>
                      {view ? formatNumber(view.currentShares, 2) : '—'}
                    </TableCell>
                    <TableCell>
                      <span
                        className={colorClass(view?.pnlTodayPct)}
                      >
                        {view ? formatPercent(view.pnlTodayPct) : '—'}
                      </span>
                    </TableCell>
                    <TableCell>{holding.firstBuyDate}</TableCell>
                    <TableCell>{view?.holdingDays ?? '—'}</TableCell>
                    <TableCell>
                      {view?.latestTransactionDate ?? '—'}
                    </TableCell>
                    <TableCell>{view?.transactionCount ?? '—'}</TableCell>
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
                              navigate(`/holdings/${holding.id}/edit`)
                            }
                          >
                            <PencilIcon className="size-4" />
                            编辑
                          </DropdownMenuItem>
                          <DropdownMenuItem
                            onClick={() =>
                              navigate(
                                `/holdings/${holding.id}/transactions/new`,
                              )
                            }
                          >
                            <PlusCircleIcon className="size-4" />
                            录入交易
                          </DropdownMenuItem>
                          <DropdownMenuItem
                            onClick={() => {
                              if (!view) {
                                showError('暂无详情数据')
                                return
                              }
                              alert(
                                [
                                  `基金：${view.fundName} (${holding.fundCode})`,
                                  `当前市值：${formatCurrency(view.currentMarketValue)}`,
                                  `持仓份额：${formatNumber(view.currentShares, 2)}`,
                                  `当前成本：${formatCurrency(view.currentCost)}`,
                                  `当日盈亏：${formatCurrency(view.pnlToday)} (${formatPercent(view.pnlTodayPct)})`,
                                  `累计盈亏：${formatCurrency(view.pnlTotal)} (${formatPercent(view.pnlTotalPct)})`,
                                  `底仓目标：${formatCurrency(view.basePosition.target)}`,
                                  `底仓区间：${formatCurrency(view.basePosition.lowerBound)} ~ ${formatCurrency(view.basePosition.upperBound)}`,
                                  `状态：${view.basePosition.status}`,
                                  `买入日期：${holding.firstBuyDate}`,
                                  `持有天数：${view.holdingDays}`,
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
                            onClick={() => handleDelete(holding.id)}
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
