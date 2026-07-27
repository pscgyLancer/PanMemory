import { useEffect, useMemo } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useNavigate, useParams } from 'react-router-dom'
import {
  useCreateTransaction,
  useHolding,
  useHoldingCurrent,
} from '@/hooks/queries'
import type { TransactionType } from '@/types/api'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import {
  Card,
  CardContent,
  CardHeader,
  CardTitle,
} from '@/components/ui/card'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { showSuccess, showApiError, showError } from '@/lib/toast'

const TRANSACTION_TYPES: { value: TransactionType; label: string; sharesSign: 1 | -1 }[] = [
  { value: 'Purchase', label: '申购', sharesSign: 1 },
  { value: 'Redemption', label: '赎回', sharesSign: -1 },
  { value: 'DividendReinvest', label: '分红再投', sharesSign: 1 },
  { value: 'ManualDividend', label: '手动分红', sharesSign: -1 },
]

const schema = z
  .object({
    type: z.enum(['Purchase', 'Redemption', 'DividendReinvest', 'ManualDividend']),
    date: z.string().min(1, '请选择日期'),
    shares: z.coerce.number().refine((v) => v !== 0, '份额不能为 0'),
    pricePerShare: z.coerce.number().positive('单价必须 > 0'),
    amount: z.coerce.number(),
    fee: z.coerce.number().min(0, '费用 ≥ 0').default(0),
    note: z.string().optional(),
  })
  .superRefine((data, ctx) => {
    if (data.type === 'Purchase' || data.type === 'DividendReinvest') {
      if (data.shares <= 0) {
        ctx.addIssue({
          path: ['shares'],
          code: 'custom',
          message: '申购 / 分红再投份额必须为正',
        })
      }
    }
    if (data.type === 'Redemption' || data.type === 'ManualDividend') {
      if (data.shares >= 0) {
        ctx.addIssue({
          path: ['shares'],
          code: 'custom',
          message: '赎回 / 手动分红份额必须为负',
        })
      }
    }
  })

type FormValues = z.infer<typeof schema>

export function CreateTransactionPage() {
  const { id } = useParams<{ id: string }>()
  const holdingId = id ? Number(id) : NaN
  const navigate = useNavigate()
  const holdingQuery = useHolding(Number.isNaN(holdingId) ? undefined : holdingId)
  const currentQuery = useHoldingCurrent(holdingId)
  const createMutation = useCreateTransaction()

  const {
    register,
    handleSubmit,
    watch,
    setValue,
    formState: { errors, isSubmitting },
  } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      type: 'Purchase',
      date: new Date().toISOString().slice(0, 10),
      shares: 0,
      pricePerShare: 0,
      amount: 0,
      fee: 0,
      note: '',
    },
  })

  const type = watch('type')
  const shares = watch('shares')
  const pricePerShare = watch('pricePerShare')

  const autoAmount = useMemo(() => {
    const s = Number(shares) || 0
    const p = Number(pricePerShare) || 0
    return Math.abs(s * p)
  }, [shares, pricePerShare])

  useEffect(() => {
    setValue('amount', autoAmount)
  }, [autoAmount, setValue])

  // 根据类型自动修正份额符号
  useEffect(() => {
    const sign = TRANSACTION_TYPES.find((t) => t.value === type)?.sharesSign
    if (!sign) return
    const cur = Number(shares) || 0
    if (sign === 1 && cur < 0) setValue('shares', Math.abs(cur))
    if (sign === -1 && cur > 0) setValue('shares', -Math.abs(cur))
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [type])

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

  const onSubmit = async (values: FormValues) => {
    try {
      await createMutation.mutateAsync({
        holdingId,
        body: {
          date: values.date,
          type: values.type,
          shares: values.shares,
          pricePerShare: values.pricePerShare,
          amount: values.amount,
          fee: values.fee,
          note: values.note,
        },
      })
      showSuccess('交易已录入')
      navigate('/', { replace: true })
    } catch (err) {
      showApiError(err, '录入失败')
    }
  }

  return (
    <div className="mx-auto max-w-2xl">
      <Card>
        <CardHeader>
          <CardTitle>
            录入交易 - 持仓 #{holding.id}（{view?.fundName ?? holding.fundCode}）
          </CardTitle>
        </CardHeader>
        <CardContent>
          {view && (
            <div className="mb-4 text-sm text-muted-foreground">
              当前份额：{view.currentShares.toFixed(2)}，当前市值：
              {view.currentMarketValue.toFixed(2)} 元
            </div>
          )}
          <form
            onSubmit={handleSubmit(onSubmit)}
            className="flex flex-col gap-4"
          >
            <div className="flex flex-col gap-2">
              <Label>交易类型</Label>
              <Select
                value={type}
                onValueChange={(v) =>
                  setValue('type', v as FormValues['type'], { shouldValidate: true })
                }
              >
                <SelectTrigger className="w-full">
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  {TRANSACTION_TYPES.map((t) => (
                    <SelectItem key={t.value} value={t.value}>
                      {t.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>

            <div className="grid grid-cols-2 gap-3">
              <div className="flex flex-col gap-2">
                <Label htmlFor="date">日期</Label>
                <Input id="date" type="date" {...register('date')} />
                {errors.date && (
                  <p className="text-xs text-destructive">
                    {errors.date.message}
                  </p>
                )}
              </div>
              <div className="flex flex-col gap-2">
                <Label htmlFor="shares">
                  份额
                  {type === 'Redemption' || type === 'ManualDividend'
                    ? '（负数）'
                    : '（正数）'}
                </Label>
                <Input
                  id="shares"
                  type="number"
                  step="0.01"
                  {...register('shares')}
                />
                {errors.shares && (
                  <p className="text-xs text-destructive">
                    {errors.shares.message}
                  </p>
                )}
              </div>
            </div>

            <div className="grid grid-cols-2 gap-3">
              <div className="flex flex-col gap-2">
                <Label htmlFor="pricePerShare">单价</Label>
                <Input
                  id="pricePerShare"
                  type="number"
                  step="0.0001"
                  {...register('pricePerShare')}
                />
                {errors.pricePerShare && (
                  <p className="text-xs text-destructive">
                    {errors.pricePerShare.message}
                  </p>
                )}
              </div>
              <div className="flex flex-col gap-2">
                <Label htmlFor="amount">金额（自动计算，可改）</Label>
                <Input
                  id="amount"
                  type="number"
                  step="0.01"
                  {...register('amount')}
                />
                {errors.amount && (
                  <p className="text-xs text-destructive">
                    {errors.amount.message}
                  </p>
                )}
              </div>
            </div>

            <div className="flex flex-col gap-2">
              <Label htmlFor="fee">费用</Label>
              <Input id="fee" type="number" step="0.01" {...register('fee')} />
              {errors.fee && (
                <p className="text-xs text-destructive">
                  {errors.fee.message}
                </p>
              )}
            </div>

            <div className="flex flex-col gap-2">
              <Label htmlFor="note">备注</Label>
              <Textarea id="note" rows={2} {...register('note')} />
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
                disabled={isSubmitting || createMutation.isPending}
              >
                {createMutation.isPending ? '提交中…' : '保存'}
              </Button>
            </div>
          </form>
        </CardContent>
      </Card>
    </div>
  )
}
