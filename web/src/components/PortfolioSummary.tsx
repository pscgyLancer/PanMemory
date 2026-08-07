import { useMemo } from 'react'
import { EyeIcon, EyeOffIcon } from 'lucide-react'
import { useHoldings, useHoldingsCurrent, useFunds } from '@/hooks/queries'
import type { HoldingView } from '@/types/api'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Button } from '@/components/ui/button'
import { formatCurrency, formatPercent, colorClass } from '@/lib/format'
import { useUiStore } from '@/stores/ui'

const HIDDEN = '****'

export function PortfolioSummary() {
  const holdingsQuery = useHoldings()
  const currentQuery = useHoldingsCurrent()
  const fundsQuery = useFunds()

  // 18:00 后显示真实数据，凌晨 6 点后切换为估算
  const showReal = useMemo(() => {
    const h = new Date().getHours()
    return h >= 18 || h < 6
  }, [])

  const summary = useMemo(() => {
    const views = new Map<number, HoldingView>()
    ;(currentQuery.data ?? []).forEach((v) => views.set(v.holdingId, v))
    let pnlToday = 0
    let estimatedPnlToday = 0
    let pnlTotal = 0
    let currentMarketValue = 0
    for (const h of holdingsQuery.data ?? []) {
      const v = views.get(h.id)
      pnlToday += v?.pnlToday ?? 0
      estimatedPnlToday += v?.estimatedPnlToday ?? 0
      pnlTotal += v?.pnlTotal ?? h.totalPnl
      currentMarketValue += v?.currentMarketValue ?? h.currentMarketValue
    }
    const todayPnl = showReal ? pnlToday : estimatedPnlToday
    const yesterdayMarketValue = currentMarketValue - todayPnl
    const todayPct =
      yesterdayMarketValue > 0 ? todayPnl / yesterdayMarketValue : 0
    return { currentMarketValue, pnlTotal, todayPnl, todayPct }
  }, [holdingsQuery.data, currentQuery.data, showReal])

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

  // 真实数据仅当今日净值已发布时才显示（过了午夜 NAV 日期 != today）
  const todayStr = new Date().toDateString()
  const hasRealData = (fundsQuery.data ?? []).some(
    (f) => f.latestNavDate != null && new Date(f.latestNavDate).toDateString() === todayStr,
  )
  const hasData = showReal ? hasRealData : estimationTime !== undefined
  const subtitle = hasData ? (showReal ? navDateStr : estimationTime) : undefined
  const label = showReal ? '今日收益' : '估算收益'
  const labelPct = showReal ? '今日涨幅' : '估算涨幅'

  const { hideAmounts, toggleHideAmounts } = useUiStore()
  const amt = (v: number) => (hideAmounts ? HIDDEN : formatCurrency(v))

  return (
    <div className="relative">
      <Button
        variant="ghost"
        size="icon"
        className="absolute -top-1 right-0 z-10 size-7"
        onClick={toggleHideAmounts}
        title={hideAmounts ? '显示金额' : '隐藏金额'}
      >
        {hideAmounts ? <EyeOffIcon className="size-4" /> : <EyeIcon className="size-4" />}
      </Button>
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <Card>
          <CardHeader>
            <CardTitle className="text-sm text-muted-foreground">
              总市值
            </CardTitle>
          </CardHeader>
          <CardContent>
            <div className="text-xl font-semibold">
              {amt(summary.currentMarketValue)}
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
            <div
              className={`text-xl font-semibold ${hideAmounts ? '' : colorClass(summary.pnlTotal)}`}
            >
              {amt(summary.pnlTotal)}
            </div>
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <CardTitle className="text-sm text-muted-foreground">
              {label}
              {subtitle && (
                <span className="ml-1 text-[10px]">{subtitle}</span>
              )}
            </CardTitle>
          </CardHeader>
          <CardContent>
            <div
              className={`text-xl font-semibold ${hasData && !hideAmounts ? colorClass(summary.todayPnl) : ''}`}
            >
              {hasData ? amt(summary.todayPnl) : '—'}
            </div>
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <CardTitle className="text-sm text-muted-foreground">
              {labelPct}
              {subtitle && (
                <span className="ml-1 text-[10px]">{subtitle}</span>
              )}
            </CardTitle>
          </CardHeader>
          <CardContent>
            <div
              className={`text-xl font-semibold ${hasData ? colorClass(summary.todayPct) : ''}`}
            >
              {hasData ? formatPercent(summary.todayPct) : '—'}
            </div>
          </CardContent>
        </Card>
      </div>
    </div>
  )
}
