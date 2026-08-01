import {
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import { api } from '@/lib/api'
import type {
  Account,
  Fund,
  GlobalTransaction,
  Holding,
  HoldingView,
  SyncApplyItem,
  SyncApplyResult,
  SyncParseItem,
  Transaction,
  TransactionType,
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

export function useMe(options?: { enabled?: boolean }) {
  return useQuery({
    queryKey: ['auth', 'me'],
    queryFn: () => api.get<{ username: string }>('/auth/me'),
    enabled: options?.enabled,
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
    mutationFn: (body: { name: string }) => api.post<Account>('/accounts', body),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['accounts'] })
    },
  })
}

export function useUpdateAccount() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ id, body }: { id: number; body: { name: string } }) =>
      api.put(`/accounts/${id}`, body),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['accounts'] })
      qc.invalidateQueries({ queryKey: ['holdings'] })
    },
  })
}

export function useDeleteAccount() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: number) => api.delete(`/accounts/${id}`),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['accounts'] })
      qc.invalidateQueries({ queryKey: ['holdings'] })
    },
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

// 一次拉全部基金（含最新净值等派生数据）
export function useFunds() {
  return useQuery({
    queryKey: ['funds'],
    queryFn: () => api.get<Fund[]>('/funds'),
  })
}

// ============ Holdings ============

export function useHoldings() {
  return useQuery({
    queryKey: ['holdings', 'all'],
    queryFn: () => api.get<Holding[]>('/holdings'),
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
  })
}

// 一次拉全部持仓的派生视图
export function useHoldingsCurrent() {
  return useQuery({
    queryKey: ['holdings', 'current'],
    queryFn: () => api.get<HoldingView[]>('/holdings/current'),
  })
}

export function useCreateHolding() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (body: {
      accountId: number
      fundCode: string
      currentMarketValue: number
      totalPnl: number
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
        currentMarketValue: number
        totalPnl: number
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
      qc.invalidateQueries({ queryKey: ['transactions', 'global'] })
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
      qc.invalidateQueries({ queryKey: ['transactions', 'global'] })
      qc.invalidateQueries({ queryKey: ['holdings', 'current', vars.holdingId] })
      qc.invalidateQueries({ queryKey: ['holdings'] })
    },
  })
}

// ============ Global Transactions (ADR-0014) ============

export function useGlobalTransactions(filters?: {
  fundCode?: string
  type?: TransactionType
}) {
  const params = new URLSearchParams()
  if (filters?.fundCode) params.set('fundCode', filters.fundCode)
  if (filters?.type) params.set('type', filters.type)
  const qs = params.toString()
  return useQuery({
    queryKey: ['transactions', 'global', filters?.fundCode, filters?.type],
    queryFn: () =>
      api.get<GlobalTransaction[]>(`/transactions${qs ? `?${qs}` : ''}`),
  })
}

// ============ 截图同步 (ADR-0014) ============

export function useSyncParse() {
  return useMutation({
    mutationFn: ({ file, accountId }: { file: File; accountId: number }) => {
      const formData = new FormData()
      formData.append('image', file)
      formData.append('accountId', String(accountId))
      return api.upload<{ items: SyncParseItem[] }>('/sync/parse', formData)
    },
  })
}

export function useSyncApply() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (body: { accountId: number; items: SyncApplyItem[] }) =>
      api.post<SyncApplyResult>('/sync/apply', body),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['holdings'] })
      qc.invalidateQueries({ queryKey: ['funds'] })
    },
  })
}

