import { Navigate } from 'react-router-dom'
import { useAuthStore } from '../../stores/auth'
import { useMe } from '../../hooks/queries'

export function ProtectedRoute({ children }: { children: React.ReactNode }) {
  const isAuthenticated = useAuthStore((s) => s.isAuthenticated)
  const logout = useAuthStore((s) => s.logout)
  const meQuery = useMe()

  // 本地状态说未登录 → 直接跳登录页
  if (!isAuthenticated) return <Navigate to="/login" replace />

  // 本地状态已登录，但后端 Cookie 失效 → 清理本地状态，跳登录页
  if (meQuery.isError) {
    logout()
    return <Navigate to="/login" replace />
  }

  return <>{children}</>
}
