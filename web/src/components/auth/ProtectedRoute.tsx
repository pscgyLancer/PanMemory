import { Navigate } from 'react-router-dom'
import { useAuthStore } from '../../stores/auth'
import { useMe } from '../../hooks/queries'

export function ProtectedRoute({ children }: { children: React.ReactNode }) {
  const isAuthenticated = useAuthStore((s) => s.isAuthenticated)
  // ponytail: 仅在本地认为已登录时才校验后端 Cookie，避免未登录态下发无意义的 /auth/me 请求。
  const meQuery = useMe({ enabled: isAuthenticated })

  if (!isAuthenticated || meQuery.isError)
    return <Navigate to="/login" replace />

  return <>{children}</>
}
