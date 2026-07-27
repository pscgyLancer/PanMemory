import { useEffect } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useNavigate, useParams } from 'react-router-dom'
import {
  useAccounts,
  useHolding,
  useUpdateHolding,
} from '@/hooks/queries'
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
  currentMarketValue: z.coerce.number().min(0, '持有金额 ≥ 0'),
  totalPnl: z.coerce.number(),
})

type FormValues = z.infer<typeof schema>

export function EditHoldingPage() {
  const { id } = useParams<{ id: string }>()
  const holdingId = id ? Number(id) : NaN
  const navigate = useNavigate()
  const holdingQuery = useHolding(Number.isNaN(holdingId) ? undefined : holdingId)
  const accountsQuery = useAccounts()
  const updateMutation = useUpdateHolding()

  const accountName = (() => {
    const acc = accountsQuery.data?.find((a) => a.id === holdingQuery.data?.accountId)
    return acc?.name ?? '—'
  })()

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
        currentMarketValue: holdingQuery.data.currentMarketValue,
        totalPnl: holdingQuery.data.totalPnl,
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

  const onSubmit = async (values: FormValues) => {
    try {
      await updateMutation.mutateAsync({
        id: holdingId,
        body: {
          currentMarketValue: values.currentMarketValue,
          totalPnl: values.totalPnl,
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
          <div className="mb-4 flex flex-col gap-1 text-sm">
            <div>
              <span className="text-muted-foreground">账户：</span>
              <span>{accountName}</span>
            </div>
            <div>
              <span className="text-muted-foreground">基金代码：</span>
              <span className="font-mono">{holding.fundCode}</span>
            </div>
          </div>
          <form onSubmit={handleSubmit(onSubmit)} className="flex flex-col gap-4">
            <div className="flex flex-col gap-2">
              <Label htmlFor="currentMarketValue">持有金额(元)</Label>
              <Input
                id="currentMarketValue"
                type="number"
                step="0.01"
                {...register('currentMarketValue')}
              />
              {errors.currentMarketValue && (
                <p className="text-xs text-destructive">
                  {errors.currentMarketValue.message}
                </p>
              )}
            </div>
            <div className="flex flex-col gap-2">
              <Label htmlFor="totalPnl">持有收益(元)</Label>
              <Input
                id="totalPnl"
                type="number"
                step="0.01"
                {...register('totalPnl')}
              />
              {errors.totalPnl && (
                <p className="text-xs text-destructive">
                  {errors.totalPnl.message}
                </p>
              )}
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
