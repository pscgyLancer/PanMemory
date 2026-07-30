import { useEffect, useCallback, useRef } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { useRefreshStore } from '@/stores/refresh'

// 受自动刷新影响的 query key 前缀
const REFRESH_KEYS = [['holdings'], ['funds']]

export function useAutoRefresh() {
  const qc = useQueryClient()
  const interval = useRefreshStore((s) => s.interval)
  const qcRef = useRef(qc)
  qcRef.current = qc

  const refresh = useCallback(() => {
    for (const key of REFRESH_KEYS) {
      qcRef.current.invalidateQueries({ queryKey: key })
    }
  }, [])

  // 每次页面加载触发一次同步（后台服务启动时已同步过则幂等跳过）
  useEffect(() => {
    fetch('/api/funds/sync', { method: 'POST', credentials: 'include' })
      .then(() => refresh())
      .catch(() => {})
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  useEffect(() => {
    if (interval <= 0) return
    const id = window.setInterval(refresh, interval)
    return () => clearInterval(id)
  }, [interval, refresh])

  return { refresh, interval }
}
