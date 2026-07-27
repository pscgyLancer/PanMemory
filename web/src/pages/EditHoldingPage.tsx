import { useEffect } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useNavigate, useParams } from 'react-router-dom'
import { useHolding, useUpdateHolding, usePortfolios, useAccounts } from '@/hooks/queries'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import {
  Card,
  CardContent,
  CardHeader,
  CardTitle,
} from '@/components/ui/card'
import { showSuccess, showApiError, showError } from '@/lib/toast'

const schema = z.object({
  firstBuyDate: z.string().min(1, '请选择买入日期'),
  targetMarketValue: z.coerce.number().positive('目标市值必须大于 0'),
  tolerancePct: z.coerce
    .number()
    .min(0, '容差百分比 ≥ 0')
    .max(1, '容差百分比 ≤ 1'),
})

type FormValues = z.infer<typeof schema>

export function EditHoldingPage() {
  const { id } = useParams<{ id: string }>()
  const holdingId = id ? Number(id) : NaN
  const navigate = useNavigate()
  const holdingQuery = useHolding(Number.isNaN(holdingId) ? undefined : holdingId)
  const updateMutation = useUpdateHolding()
  const accountsQuery = useAccounts()
  const portfoliosQuery = usePortfolios()

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<FormValues>({
    resolver: zodResolver(schema),
  })

  useEffect(() => {
    if (holdingQuery.data) {
      reset({
        firstBuyDate: holdingQuery.data.firstBuyDate,
        targetMarketValue: holdingQuery.data.targetMarketValue,
        tolerancePct: holdingQuery.data.tolerancePct,
      })
    }
  }, [holdingQuery.data, reset])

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
        加载持仓失败：{holdingQuery.error instanceof Error ? holdingQuery.error.message : '未知错误'}
      </div>
    )
  }

  const holding = holdingQuery.data
  const portfolio = (portfoliosQuery.data ?? []).find((p) => p.id === holding.portfolioId)
  const account = (accountsQuery.data ?? []).find((a) => a.id === portfolio?.accountId)

  const onSubmit = async (values: FormValues) => {
    try {
      await updateMutation.mutateAsync({
        id: holdingId,
        body: {
          firstBuyDate: values.firstBuyDate,
          targetMarketValue: values.targetMarketValue,
          tolerancePct: values.tolerancePct,
        },
      })
      showSuccess('已更新持仓')
      navigate('/', { replace: true })
    } catch (err) {
      showApiError(err, '更新失败')
    }
  }

  return (
    <div className="mx-auto max-w-2xl">
      <Card>
        <CardHeader>
          <CardTitle>编辑持仓 #{holding.id}</CardTitle>
        </CardHeader>
        <CardContent>
          <div className="mb-4 grid grid-cols-2 gap-2 text-sm">
            <div>
              <span className="text-muted-foreground">基金代码：</span>
              <span className="font-mono">{holding.fundCode}</span>
            </div>
            <div>
              <span className="text-muted-foreground">所属组合：</span>
              <span>{portfolio?.name ?? `#${holding.portfolioId}`}</span>
            </div>
            <div>
              <span className="text-muted-foreground">所属账户：</span>
              <span>{account?.name ?? '—'}</span>
            </div>
            <div>
              <span className="text-muted-foreground">期初快照：</span>
              <span>
                {holding.initialSnapshotShares} 份 @ {holding.initialSnapshotCostPerShare}
              </span>
            </div>
          </div>
          <form onSubmit={handleSubmit(onSubmit)} className="flex flex-col gap-4">
            <div className="flex flex-col gap-2">
              <Label htmlFor="firstBuyDate">首次买入日期</Label>
              <Input id="firstBuyDate" type="date" {...register('firstBuyDate')} />
              {errors.firstBuyDate && (
                <p className="text-xs text-destructive">
                  {errors.firstBuyDate.message}
                </p>
              )}
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div className="flex flex-col gap-2">
                <Label htmlFor="targetMarketValue">底仓目标市值(元)</Label>
                <Input
                  id="targetMarketValue"
                  type="number"
                  step="0.01"
                  {...register('targetMarketValue')}
                />
                {errors.targetMarketValue && (
                  <p className="text-xs text-destructive">
                    {errors.targetMarketValue.message}
                  </p>
                )}
              </div>
              <div className="flex flex-col gap-2">
                <Label htmlFor="tolerancePct">容差百分比(0-1)</Label>
                <Input
                  id="tolerancePct"
                  type="number"
                  step="0.01"
                  {...register('tolerancePct')}
                />
                {errors.tolerancePct && (
                  <p className="text-xs text-destructive">
                    {errors.tolerancePct.message}
                  </p>
                )}
              </div>
            </div>
            <div className="flex justify-end gap-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => navigate(-1)}
              >
                取消
              </Button>
              <Button
                type="submit"
                disabled={isSubmitting || updateMutation.isPending}
              >
                {updateMutation.isPending ? '提交中…' : '保存'}
              </Button>
            </div>
          </form>
        </CardContent>
      </Card>
    </div>
  )
}
