import {
  useMutation,
  useQuery,
  useQueryClient,
  useQueries,
} from '@tanstack/react-query'
import { api } from '@/lib/api'
import type {
  Account,
  Alert,
  Fund,
  Holding,
  HoldingView,
  Portfolio,
  Transaction,
  TransactionType,
  WebhookConfig,
  WebhookPlatform,
} from '@/types/api'

// ============ Auth ============

export function useLogin() {
  return useMutation({
    mutationFn: (body: { username: string; password: string }) =>
      api.post<{ username: string }>('/auth/login', body),
  })
}

export function useLogout() {
  return useMutation({
    mutationFn: () => api.post('/auth/logout', undefined),
  })
}

export function useMe() {
  return useQuery({
    queryKey: ['auth', 'me'],
    queryFn: () => api.get<{ username: string }>('/auth/me'),
  })
}

// ============ Accounts ============

export function useAccounts() {
  return useQuery({
    queryKey: ['accounts'],
    queryFn: () => api.get<Account[]>('/accounts'),
  })
}

export function useCreateAccount() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (body: { name: string; type: Account['type'] }) =>
      api.post<Account>('/accounts', body),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['accounts'] }),
  })
}

export function useUpdateAccount() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({
      id,
      body,
    }: {
      id: number
      body: { name: string; type: Account['type'] }
    }) => api.put(`/accounts/${id}`, body),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['accounts'] }),
  })
}

export function useDeleteAccount() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: number) => api.delete(`/accounts/${id}`),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['accounts'] })
      qc.invalidateQueries({ queryKey: ['portfolios'] })
    },
  })
}

// ============ Portfolios ============

export function usePortfolios(accountId?: number) {
  const qs = accountId != null ? `?accountId=${accountId}` : ''
  return useQuery({
    queryKey: ['portfolios', accountId ?? 'all'],
    queryFn: () => api.get<Portfolio[]>(`/portfolios${qs}`),
  })
}

export function useCreatePortfolio() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (body: {
      accountId: number
      name: string
      description?: string
    }) => api.post<Portfolio>('/portfolios', body),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['portfolios'] }),
  })
}

export function useUpdatePortfolio() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({
      id,
      body,
    }: {
      id: number
      body: { name: string; description?: string }
    }) => api.put(`/portfolios/${id}`, body),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['portfolios'] }),
  })
}

export function useDeletePortfolio() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: number) => api.delete(`/portfolios/${id}`),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['portfolios'] }),
  })
}

// ============ Funds ============

export function useFundSearch(keyword: string, enabled = true) {
  return useQuery({
    queryKey: ['funds', 'search', keyword],
    queryFn: () => api.get<Fund[]>(`/funds?keyword=${encodeURIComponent(keyword)}`),
    enabled: enabled && keyword.length >= 2,
  })
}

export function useFund(code: string) {
  return useQuery({
    queryKey: ['funds', code],
    queryFn: () => api.get<Fund>(`/funds/${code}`),
    enabled: !!code,
  })
}

// ============ Holdings ============

export function useHoldings(portfolioId?: number) {
  const qs = portfolioId != null ? `?portfolioId=${portfolioId}` : ''
  return useQuery({
    queryKey: ['holdings', portfolioId ?? 'all'],
    queryFn: () => api.get<Holding[]>(`/holdings${qs}`),
    refetchInterval: 30_000,
  })
}

export function useHolding(id?: number) {
  return useQuery({
    queryKey: ['holdings', 'detail', id],
    queryFn: () => api.get<Holding>(`/holdings/${id}`),
    enabled: id != null,
  })
}

export function useHoldingCurrent(id: number) {
  return useQuery({
    queryKey: ['holdings', 'current', id],
    queryFn: () => api.get<HoldingView>(`/holdings/${id}/current`),
    enabled: id != null,
    refetchInterval: 30_000,
  })
}

export function useHoldingsCurrent(holdingIds: number[]) {
  return useQueries({
    queries: holdingIds.map((id) => ({
      queryKey: ['holdings', 'current', id] as const,
      queryFn: () => api.get<HoldingView>(`/holdings/${id}/current`),
      refetchInterval: 30_000,
      enabled: id != null,
    })),
  })
}

export function useCreateHolding() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (body: {
      fundCode: string
      portfolioId: number
      firstBuyDate: string
      targetMarketValue: number
      tolerancePct: number
      initialSnapshot: {
        shares: number
        costPerShare: number
        date: string
      }
    }) => api.post<Holding>('/holdings', body),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['holdings'] })
    },
  })
}

export function useUpdateHolding() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({
      id,
      body,
    }: {
      id: number
      body: {
        firstBuyDate: string
        targetMarketValue: number
        tolerancePct: number
      }
    }) => api.put(`/holdings/${id}`, body),
    onSuccess: (_data, vars) => {
      qc.invalidateQueries({ queryKey: ['holdings'] })
      qc.invalidateQueries({ queryKey: ['holdings', 'detail', vars.id] })
      qc.invalidateQueries({ queryKey: ['holdings', 'current', vars.id] })
    },
  })
}

export function useDeleteHolding() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: number) => api.delete(`/holdings/${id}`),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['holdings'] })
      qc.invalidateQueries({ queryKey: ['alerts'] })
    },
  })
}

export function useUpdateBasePosition() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({
      id,
      body,
    }: {
      id: number
      body: { targetMarketValue: number; tolerancePct: number }
    }) => api.put(`/holdings/${id}/base-position`, body),
    onSuccess: (_data, vars) => {
      qc.invalidateQueries({ queryKey: ['holdings', 'current', vars.id] })
      qc.invalidateQueries({ queryKey: ['holdings'] })
    },
  })
}

// ============ Transactions ============

export function useTransactions(holdingId: number) {
  return useQuery({
    queryKey: ['transactions', holdingId],
    queryFn: () =>
      api.get<Transaction[]>(`/holdings/${holdingId}/transactions`),
    enabled: holdingId != null,
  })
}

export function useCreateTransaction() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({
      holdingId,
      body,
    }: {
      holdingId: number
      body: {
        date: string
        type: TransactionType
        shares: number
        pricePerShare: number
        amount: number
        fee: number
        note?: string
      }
    }) =>
      api.post<Transaction>(`/holdings/${holdingId}/transactions`, body),
    onSuccess: (_data, vars) => {
      qc.invalidateQueries({ queryKey: ['transactions', vars.holdingId] })
      qc.invalidateQueries({ queryKey: ['holdings', 'current', vars.holdingId] })
      qc.invalidateQueries({ queryKey: ['holdings'] })
    },
  })
}

export function useDeleteTransaction() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({
      holdingId,
      txnId,
    }: {
      holdingId: number
      txnId: number
    }) => api.delete(`/holdings/${holdingId}/transactions/${txnId}`),
    onSuccess: (_data, vars) => {
      qc.invalidateQueries({ queryKey: ['transactions', vars.holdingId] })
      qc.invalidateQueries({ queryKey: ['holdings', 'current', vars.holdingId] })
      qc.invalidateQueries({ queryKey: ['holdings'] })
    },
  })
}

// ============ Alerts ============

export function useUnreadAlerts() {
  return useQuery({
    queryKey: ['alerts', 'unread'],
    queryFn: () => api.get<Alert[]>('/alerts/unread'),
    refetchInterval: 60_000,
  })
}

export function useMarkAlertRead() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: number) => api.post(`/alerts/${id}/read`, undefined),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['alerts'] }),
  })
}

// ============ Webhooks ============

export function useWebhooks() {
  return useQuery({
    queryKey: ['webhooks'],
    queryFn: () => api.get<WebhookConfig[]>('/webhooks'),
  })
}

export function useCreateWebhook() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (body: {
      name: string
      url: string
      secret?: string
      platform: WebhookPlatform
      enabled: boolean
    }) => api.post<WebhookConfig>('/webhooks', body),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['webhooks'] }),
  })
}

export function useUpdateWebhook() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({
      id,
      body,
    }: {
      id: number
      body: {
        name: string
        url: string
        secret?: string
        platform: WebhookPlatform
        enabled: boolean
      }
    }) => api.put(`/webhooks/${id}`, body),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['webhooks'] }),
  })
}

export function useDeleteWebhook() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: number) => api.delete(`/webhooks/${id}`),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['webhooks'] }),
  })
}

export function useTestWebhook() {
  return useMutation({
    mutationFn: (id: number) =>
      api.post<{ success?: boolean; message?: string }>(
        `/webhooks/${id}/test`,
        undefined,
      ),
  })
}
