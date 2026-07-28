import { useNavigate, useParams } from 'react-router-dom'
import {
  ArrowLeftIcon,
  PlusIcon,
  Trash2Icon,
} from 'lucide-react'
import {
  useHolding,
  useHoldingCurrent,
  useTransactions,
  useDeleteTransaction,
} from '@/hooks/queries'
import type { TransactionType } from '@/types/api'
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
import { Button } from '@/components/ui/button'
import { Badge } from '@/components/ui/badge'
import {
  formatCurrency,
  formatNumber,
  colorClass,
} from '@/lib/format'
import { showSuccess, showApiError, showError } from '@/lib/toast'

const TYPE_META: Record<
  TransactionType,
  { label: string; variant: 'destructive' | 'secondary' | 'default' | 'outline' }
> = {
  Purchase: { label: '申购', variant: 'destructive' },
  Redemption: { label: '赎回', variant: 'secondary' },
  DividendReinvest: { label: '分红再投', variant: 'default' },
  ManualDividend: { label: '手动分红', variant: 'outline' },
}

export function TransactionHistoryPage() {
  const { id } = useParams<{ id: string }>()
  const holdingId = id ? Number(id) : NaN
  const navigate = useNavigate()

  const holdingQuery = useHolding(Number.isNaN(holdingId) ? undefined : holdingId)
  const currentQuery = useHoldingCurrent(holdingId)
  const txnsQuery = useTransactions(holdingId)
  const deleteMutation = useDeleteTransaction()

  if (Number.isNaN(holdingId)) {
    showError('无效的持仓 ID')
    navigate('/', { replace: true })
    return null
  }

  if (holdingQuery.isLoading) {
    return <div className="p-4 text-sm text-muted-foreground">加载中…</div>
  }

  if (holdingQuery.isError || !holdingQuery.data) {
    return (
      <div className="p-4 text-sm text-destructive">
        加载持仓失败：
        {holdingQuery.error instanceof Error ? holdingQuery.error.message : '未知错误'}
      </div>
    )
  }

  const holding = holdingQuery.data
  const view = currentQuery.data
  const txns = (txnsQuery.data ?? []).slice().sort((a, b) =>
    a.date < b.date ? 1 : a.date > b.date ? -1 : 0,
  )

  const handleDelete = async (txnId: number) => {
    if (!confirm('确认删除此交易记录？')) return
    try {
      await deleteMutation.mutateAsync({ holdingId, txnId })
      showSuccess('交易已删除')
    } catch (err) {
      showApiError(err, '删除失败')
    }
  }

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-center gap-2">
        <Button
          variant="ghost"
          size="icon-sm"
          onClick={() => navigate('/')}
        >
          <ArrowLeftIcon className="size-4" />
        </Button>
        <h1 className="text-lg font-semibold">交易记录</h1>
        <Button
          className="ml-auto"
          onClick={() => navigate(`/holdings/${holdingId}/transactions/new`)}
        >
          <PlusIcon className="size-4" />
          录入交易
        </Button>
      </div>

      <Card>
        <CardHeader>
          <CardTitle className="text-sm">
            持仓 #{holding.id}
          </CardTitle>
        </CardHeader>
        <CardContent className="flex flex-wrap gap-x-6 gap-y-1 text-sm">
          <div>
            <span className="text-muted-foreground">基金代码：</span>
            <span className="font-mono">{holding.fundCode}</span>
          </div>
          <div>
            <span className="text-muted-foreground">基金名称：</span>
            <span>{view?.fundName ?? holding.fundCode}</span>
          </div>
          {view && (
            <>
              <div>
                <span className="text-muted-foreground">当前份额：</span>
                {formatNumber(view.currentShares, 2)}
              </div>
              <div>
                <span className="text-muted-foreground">当前市值：</span>
                {formatCurrency(view.currentMarketValue)}
              </div>
            </>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardContent className="p-0">
          {txnsQuery.isLoading ? (
            <div className="p-8 text-center text-sm text-muted-foreground">
              加载中…
            </div>
          ) : txns.length === 0 ? (
            <div className="p-8 text-center text-sm text-muted-foreground">
              暂无交易记录
            </div>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>日期</TableHead>
                  <TableHead>类型</TableHead>
                  <TableHead className="text-right">份额</TableHead>
                  <TableHead className="text-right">单价</TableHead>
                  <TableHead className="text-right">金额</TableHead>
                  <TableHead className="text-right">费用</TableHead>
                  <TableHead>备注</TableHead>
                  <TableHead className="text-right">操作</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {txns.map((t) => {
                  const meta = TYPE_META[t.type]
                  return (
                    <TableRow key={t.id}>
                      <TableCell className="whitespace-nowrap">
                        {t.date}
                      </TableCell>
                      <TableCell>
                        <Badge variant={meta.variant}>{meta.label}</Badge>
                      </TableCell>
                      <TableCell className="text-right">
                        {formatNumber(t.shares, 2)}
                      </TableCell>
                      <TableCell className="text-right">
                        {formatNumber(t.pricePerShare, 4)}
                      </TableCell>
                      <TableCell className={`text-right ${colorClass(t.amount)}`}>
                        {formatCurrency(t.amount)}
                      </TableCell>
                      <TableCell className="text-right">
                        {formatCurrency(t.fee)}
                      </TableCell>
                      <TableCell className="max-w-40 truncate">
                        {t.note ?? '—'}
                      </TableCell>
                      <TableCell className="text-right">
                        <Button
                          variant="ghost"
                          size="icon-sm"
                          disabled={deleteMutation.isPending}
                          onClick={() => handleDelete(t.id)}
                        >
                          <Trash2Icon className="size-3.5" />
                        </Button>
                      </TableCell>
                    </TableRow>
                  )
                })}
              </TableBody>
            </Table>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
