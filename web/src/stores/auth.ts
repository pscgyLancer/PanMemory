import { create } from 'zustand'
import { persist } from 'zustand/middleware'

interface AuthState {
  isAuthenticated: boolean
  username: string | null
  login: (username: string) => void
  logout: () => void
}

// ponytail: 持久化到 localStorage，刷新后状态不丢失。
// 真正的鉴权仍在后端 Cookie（HttpOnly），这里只是前端路由守卫的快速判断。
// ProtectedRoute 会用 useMe() 校验 Cookie 实际有效性。
export const useAuthStore = create<AuthState>()(
  persist(
    (set) => ({
      isAuthenticated: false,
      username: null,
      login: (username) => set({ isAuthenticated: true, username }),
      logout: () => set({ isAuthenticated: false, username: null }),
    }),
    { name: 'panmemory-auth' },
  ),
)
