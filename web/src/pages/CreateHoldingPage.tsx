import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useNavigate } from 'react-router-dom'
import {
  useAccounts,
  useCreateHolding,
  useFundSearch,
  usePortfolios,
} from '@/hooks/queries'
import type { Fund } from '@/types/api'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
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
import { showSuccess, showApiError } from '@/lib/toast'

const schema = z.object({
  fundCode: z.string().min(6, '请选择基金').max(6),
  portfolioId: z.coerce.number().int().positive('请选择组合'),
  firstBuyDate: z.string().min(1, '请选择买入日期'),
  targetMarketValue: z.coerce.number().positive('目标市值必须大于 0'),
  tolerancePct: z.coerce
    .number()
    .min(0, '容差百分比 ≥ 0')
    .max(1, '容差百分比 ≤ 1'),
  snapshotShares: z.coerce.number().positive('份额必须大于 0'),
  snapshotCostPerShare: z.coerce.number().positive('成本单价必须大于 0'),
  snapshotDate: z.string().min(1, '请选择快照日期'),
})

type FormValues = z.infer<typeof schema>

export function CreateHoldingPage() {
  const navigate = useNavigate()
  const createMutation = useCreateHolding()
  const accountsQuery = useAccounts()
  const [accountId, setAccountId] = useState<string>('')
  const portfoliosQuery = usePortfolios(
    accountId ? Number(accountId) : undefined,
  )

  const [fundKeyword, setFundKeyword] = useState('')
  const [selectedFund, setSelectedFund] = useState<Fund | null>(null)
  const fundsQuery = useFundSearch(fundKeyword)

  const {
    register,
    handleSubmit,
    setValue,
    watch,
    formState: { errors, isSubmitting },
  } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      fundCode: '',
      portfolioId: 0,
      firstBuyDate: new Date().toISOString().slice(0, 10),
      targetMarketValue: 10000,
      tolerancePct: 0.1,
      snapshotShares: 0,
      snapshotCostPerShare: 0,
      snapshotDate: new Date().toISOString().slice(0, 10),
    },
  })

  const portfolioId = watch('portfolioId')

  const onSelectFund = (f: Fund) => {
    setSelectedFund(f)
    setValue('fundCode', f.code, { shouldValidate: true })
    setFundKeyword('')
  }

  const onSubmit = async (values: FormValues) => {
    try {
      await createMutation.mutateAsync({
        fundCode: values.fundCode,
        portfolioId: values.portfolioId,
        firstBuyDate: values.firstBuyDate,
        targetMarketValue: values.targetMarketValue,
        tolerancePct: values.tolerancePct,
        initialSnapshot: {
          shares: values.snapshotShares,
          costPerShare: values.snapshotCostPerShare,
          date: values.snapshotDate,
        },
      })
      showSuccess('持仓已创建')
      navigate('/', { replace: true })
    } catch (err) {
      showApiError(err, '创建失败')
    }
  }

  return (
    <div className="mx-auto max-w-2xl">
      <Card>
        <CardHeader>
          <CardTitle>新增持仓</CardTitle>
        </CardHeader>
        <CardContent>
          <form
            onSubmit={handleSubmit(onSubmit)}
            className="flex flex-col gap-4"
          >
            {/* 基金搜索 */}
            <div className="flex flex-col gap-2">
              <Label htmlFor="fundKeyword">基金代码 / 名称</Label>
              <Input
                id="fundKeyword"
                value={fundKeyword}
                placeholder="输入代码或名称前 2 位搜索"
                onChange={(e) => {
                  setFundKeyword(e.target.value)
                  setSelectedFund(null)
                }}
              />
              {selectedFund && (
                <p className="text-xs text-muted-foreground">
                  已选：{selectedFund.name} ({selectedFund.code})
                </p>
              )}
              {!selectedFund &&
                fundKeyword.length >= 2 &&
                fundsQuery.data &&
                fundsQuery.data.length > 0 && (
                  <div className="rounded-lg border bg-popover p-1 text-sm">
                    {fundsQuery.data.slice(0, 10).map((f) => (
                      <button
                        key={f.code}
                        type="button"
                        onClick={() => onSelectFund(f)}
                        className="block w-full px-2 py-1 text-left hover:bg-accent rounded-md"
                      >
                        {f.name}{' '}
                        <span className="font-mono text-xs text-muted-foreground">
                          {f.code}
                        </span>
                      </button>
                    ))}
                  </div>
                )}
              {!selectedFund &&
                fundKeyword.length >= 2 &&
                !fundsQuery.isLoading &&
                fundsQuery.data &&
                fundsQuery.data.length === 0 && (
                  <p className="text-xs text-muted-foreground">无匹配基金</p>
                )}
              {errors.fundCode && (
                <p className="text-xs text-destructive">
                  {errors.fundCode.message}
                </p>
              )}
            </div>

            {/* 账户 / 组合 */}
            <div className="grid grid-cols-2 gap-3">
              <div className="flex flex-col gap-2">
                <Label>账户</Label>
                <Select
                  value={accountId}
                  onValueChange={(v) => {
                    setAccountId(String(v))
                    setValue('portfolioId', 0, { shouldValidate: true })
                  }}
                >
                  <SelectTrigger className="w-full">
                    <SelectValue placeholder="选择账户" />
                  </SelectTrigger>
                  <SelectContent>
                    {(accountsQuery.data ?? []).map((a) => (
                      <SelectItem key={a.id} value={String(a.id)}>
                        {a.name}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </div>
              <div className="flex flex-col gap-2">
                <Label>组合</Label>
                <Select
                  value={portfolioId ? String(portfolioId) : ''}
                  onValueChange={(v) =>
                    setValue('portfolioId', Number(v), { shouldValidate: true })
                  }
                  disabled={!accountId}
                >
                  <SelectTrigger className="w-full">
                    <SelectValue placeholder="选择组合" />
                  </SelectTrigger>
                  <SelectContent>
                    {(portfoliosQuery.data ?? []).map((p) => (
                      <SelectItem key={p.id} value={String(p.id)}>
                        {p.name}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
                {errors.portfolioId && (
                  <p className="text-xs text-destructive">
                    {errors.portfolioId.message}
                  </p>
                )}
              </div>
            </div>

            <div className="grid grid-cols-2 gap-3">
              <div className="flex flex-col gap-2">
                <Label htmlFor="firstBuyDate">首次买入日期</Label>
                <Input id="firstBuyDate" type="date" {...register('firstBuyDate')} />
                {errors.firstBuyDate && (
                  <p className="text-xs text-destructive">
                    {errors.firstBuyDate.message}
                  </p>
                )}
              </div>
              <div className="flex flex-col gap-2">
                <Label htmlFor="snapshotDate">期初快照日期</Label>
                <Input
                  id="snapshotDate"
                  type="date"
                  {...register('snapshotDate')}
                />
                {errors.snapshotDate && (
                  <p className="text-xs text-destructive">
                    {errors.snapshotDate.message}
                  </p>
                )}
              </div>
            </div>

            <div className="grid grid-cols-2 gap-3">
              <div className="flex flex-col gap-2">
                <Label htmlFor="snapshotShares">期初份额</Label>
                <Input
                  id="snapshotShares"
                  type="number"
                  step="0.01"
                  {...register('snapshotShares')}
                />
                {errors.snapshotShares && (
                  <p className="text-xs text-destructive">
                    {errors.snapshotShares.message}
                  </p>
                )}
              </div>
              <div className="flex flex-col gap-2">
                <Label htmlFor="snapshotCostPerShare">期初成本单价</Label>
                <Input
                  id="snapshotCostPerShare"
                  type="number"
                  step="0.0001"
                  {...register('snapshotCostPerShare')}
                />
                {errors.snapshotCostPerShare && (
                  <p className="text-xs text-destructive">
                    {errors.snapshotCostPerShare.message}
                  </p>
                )}
              </div>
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
              <Button type="submit" disabled={isSubmitting || createMutation.isPending}>
                {createMutation.isPending ? '提交中…' : '保存'}
              </Button>
            </div>
          </form>
        </CardContent>
      </Card>
    </div>
  )
}
