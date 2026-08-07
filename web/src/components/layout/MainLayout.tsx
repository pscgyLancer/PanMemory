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
            <NavLink to="/" end className="font-semibold hover:text-primary">
              基金
            </NavLink>
          </nav>
          <div className="ml-auto flex items-center gap-4">
            <NavLink
              to="/accounts"
              className="text-sm text-muted-foreground hover:text-primary"
            >
              账户管理
            </NavLink>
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
