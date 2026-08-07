import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useGlobalTransactions } from '@/hooks/queries'
import { PortfolioSummary } from '@/components/PortfolioSummary'
import type { TransactionType } from '@/types/api'
import {
  Card,
  CardContent,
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
import { Badge } from '@/components/ui/badge'
import { formatCurrency, formatNumber, colorClass } from '@/lib/format'

const TYPE_META: Record<
  TransactionType,
  { label: string; variant: 'destructive' | 'secondary' | 'default' | 'outline' }
> = {
  Purchase: { label: '申购', variant: 'destructive' },
  Redemption: { label: '赎回', variant: 'secondary' },
  DividendReinvest: { label: '分红再投', variant: 'default' },
  ManualDividend: { label: '手动分红', variant: 'outline' },
}

export function GlobalTransactionsPage() {
  const navigate = useNavigate()
  const [typeFilter, setTypeFilter] = useState<string>('all')

  const txnsQuery = useGlobalTransactions({
    type: typeFilter === 'all' ? undefined : (typeFilter as TransactionType),
  })

  const txns = txnsQuery.data ?? []

  return (
    <div className="flex flex-col gap-4">
      <PortfolioSummary />
      <div className="flex items-center gap-2">
        <h1 className="text-lg font-semibold">交易记录</h1>
        <div className="ml-auto">
          <Select value={typeFilter} onValueChange={(v) => setTypeFilter(v as string)}>
            <SelectTrigger className="w-32">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value="all">全部类型</SelectItem>
              <SelectItem value="Purchase">申购</SelectItem>
              <SelectItem value="Redemption">赎回</SelectItem>
              <SelectItem value="DividendReinvest">分红再投</SelectItem>
              <SelectItem value="ManualDividend">手动分红</SelectItem>
            </SelectContent>
          </Select>
        </div>
      </div>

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
                  <TableHead>基金</TableHead>
                  <TableHead>账户</TableHead>
                  <TableHead>类型</TableHead>
                  <TableHead className="text-right">份额</TableHead>
                  <TableHead className="text-right">单价</TableHead>
                  <TableHead className="text-right">金额</TableHead>
                  <TableHead className="text-right">费用</TableHead>
                  <TableHead>备注</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {txns.map((t) => {
                  const meta = TYPE_META[t.type]
                  return (
                    <TableRow
                      key={t.id}
                      className="cursor-pointer hover:bg-accent/50"
                      onClick={() =>
                        navigate(`/holdings/${t.holdingId}/transactions`)
                      }
                    >
                      <TableCell className="whitespace-nowrap">
                        {t.date}
                      </TableCell>
                      <TableCell>
                        <div className="flex flex-col">
                          <span className="text-sm">{t.fundName}</span>
                          <span className="font-mono text-xs text-muted-foreground">
                            {t.fundCode}
                          </span>
                        </div>
                      </TableCell>
                      <TableCell className="text-xs text-muted-foreground">
                        {t.accountName || '—'}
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
                      <TableCell
                        className={`text-right ${colorClass(t.type === 'Redemption' || t.type === 'ManualDividend' ? -t.amount : t.amount)}`}
                      >
                        {formatCurrency(t.amount)}
                      </TableCell>
                      <TableCell className="text-right">
                        {formatCurrency(t.fee)}
                      </TableCell>
                      <TableCell className="max-w-40 truncate">
                        {t.note ?? '—'}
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
