import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useNavigate, useSearchParams } from 'react-router-dom'
import {
  useAccounts,
  useCreateHolding,
  useFund,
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
import { showSuccess, showApiError } from '@/lib/toast'

const schema = z.object({
  accountId: z.coerce.number().int().positive('请选择账户'),
  fundCode: z.string().min(6, '请输入6位基金代码').max(6),
  currentMarketValue: z.coerce.number().min(0, '持有金额 ≥ 0'),
  totalPnl: z.coerce.number(),
})

type FormValues = z.infer<typeof schema>

export function CreateHoldingPage() {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const createMutation = useCreateHolding()
  const accountsQuery = useAccounts()
  const accounts = accountsQuery.data ?? []

  const [selectedFund, setSelectedFund] = useState<Fund | null>(null)

  const {
    register,
    handleSubmit,
    setValue,
    watch,
    formState: { errors, isSubmitting },
  } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      accountId: 0,
      fundCode: '',
      currentMarketValue: 0,
      totalPnl: 0,
    },
  })

  const accountId = watch('accountId')
  const fundCode = watch('fundCode')

  // 从 URL 参数带入账户，或默认选第一个
  useEffect(() => {
    if (accounts.length === 0) return
    const urlAccountId = searchParams.get('accountId')
    const defaultId = urlAccountId
      ? Number(urlAccountId)
      : accounts[0].id
    setValue('accountId', defaultId, { shouldValidate: true })
  }, [accounts, searchParams, setValue])

  // 输入 6 位代码时自动抓取基金信息
  const fundQuery = useFund(fundCode.length === 6 ? fundCode : '')
  useEffect(() => {
    if (fundQuery.data) {
      setSelectedFund(fundQuery.data)
    } else if (fundCode.length !== 6) {
      setSelectedFund(null)
    }
  }, [fundQuery.data, fundCode])

  const onSubmit = async (values: FormValues) => {
    try {
      await createMutation.mutateAsync({
        accountId: values.accountId,
        fundCode: values.fundCode,
        currentMarketValue: values.currentMarketValue,
        totalPnl: values.totalPnl,
      })
      showSuccess('持仓已创建')
      navigate('/', { replace: true })
    } catch (err) {
      showApiError(err, '创建失败')
    }
  }

  if (accountsQuery.isLoading) {
    return <div className="p-4 text-sm text-muted-foreground">加载中…</div>
  }

  if (accounts.length === 0) {
    return (
      <div className="mx-auto max-w-2xl">
        <Card>
          <CardContent className="p-6 text-center text-sm text-muted-foreground">
            尚未创建账户，请先
            <Button
              variant="link"
              className="px-1"
              onClick={() => navigate('/accounts')}
            >
              新增账户
            </Button>
          </CardContent>
        </Card>
      </div>
    )
  }

  // 找到当前账户名
  const currentAccount = accounts.find((a) => a.id === accountId)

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
            {/* 账户（只读，来自 Tab 选择） */}
            <div className="flex flex-col gap-2">
              <Label>账户</Label>
              <div className="rounded-md border px-3 py-2 text-sm bg-muted/50">
                {currentAccount?.name ?? '—'}
              </div>
            </div>

            {/* 基金代码输入 */}
            <div className="flex flex-col gap-2">
              <Label htmlFor="fundCode">基金代码</Label>
              <Input
                id="fundCode"
                value={fundCode}
                placeholder="输入6位基金代码"
                maxLength={6}
                onChange={(e) => {
                  const val = e.target.value.replace(/\D/g, '').slice(0, 6)
                  setValue('fundCode', val, { shouldValidate: true })
                  if (val.length !== 6) setSelectedFund(null)
                }}
              />
              {selectedFund && (
                <p className="text-xs text-muted-foreground">
                  {selectedFund.name} · 最新净值 {selectedFund.latestNav ?? '—'}（{selectedFund.latestNavDate?.slice(0, 10) ?? '—'}）
                </p>
              )}
              {!selectedFund && fundCode.length === 6 && !fundQuery.isLoading && (
                <p className="text-xs text-yellow-600">未找到该基金，请检查代码</p>
              )}
              {errors.fundCode && (
                <p className="text-xs text-destructive">
                  {errors.fundCode.message}
                </p>
              )}
            </div>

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

