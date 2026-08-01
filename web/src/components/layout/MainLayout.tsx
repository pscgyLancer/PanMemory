import { Outlet, NavLink, useNavigate } from 'react-router-dom'
import { useAuthStore } from '../../stores/auth'
import { useLogout } from '@/hooks/queries'
import { Toaster } from '@/components/ui/toast'

export function MainLayout() {
  const navigate = useNavigate()
  const logout = useAuthStore((s) => s.logout)
  const logoutMutation = useLogout()

  const handleLogout = async () => {
    try {
      await logoutMutation.mutateAsync()
    } catch {
      // 忽略登出失败
    } finally {
      logout()
      navigate('/login', { replace: true })
    }
  }

  return (
    <div className="min-h-screen bg-background">
      <Toaster />
      <header className="border-b">
        <div className="container mx-auto flex h-14 items-center px-4">
          <nav className="flex items-center gap-4">
            <NavLink to="/" className="font-semibold hover:text-primary">
              持仓
            </NavLink>
            <NavLink to="/transactions" className="font-semibold hover:text-primary">
              交易记录
            </NavLink>
            <NavLink to="/sync" className="font-semibold hover:text-primary">
              截图同步
            </NavLink>
            <NavLink to="/accounts" className="font-semibold hover:text-primary">
              账户
            </NavLink>
          </nav>
          <div className="ml-auto">
            <button
              onClick={handleLogout}
              className="text-sm text-muted-foreground hover:text-primary"
            >
              登出
            </button>
          </div>
        </div>
      </header>
      <main className="container mx-auto p-4">
        <Outlet />
      </main>
    </div>
  )
}
