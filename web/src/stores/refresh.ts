import { create } from 'zustand'
import { persist } from 'zustand/middleware'

interface RefreshState {
  interval: number
  setInterval: (ms: number) => void
}

// 自动刷新间隔，持久化到 localStorage，默认 30s
export const useRefreshStore = create<RefreshState>()(
  persist(
    (set) => ({
      interval: 30_000,
      setInterval: (ms: number) => set({ interval: ms }),
    }),
    { name: 'panmemory-refresh' },
  ),
)
