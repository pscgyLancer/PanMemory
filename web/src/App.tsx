import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MainLayout } from './components/layout/MainLayout'
import { ProtectedRoute } from './components/auth/ProtectedRoute'
import { LoginPage } from './pages/LoginPage'
import { HoldingsPage } from './pages/HoldingsPage'
import { AccountsPage } from './pages/AccountsPage'
import { CreateHoldingPage } from './pages/CreateHoldingPage'
import { EditHoldingPage } from './pages/EditHoldingPage'
import { CreateTransactionPage } from './pages/CreateTransactionPage'
import { TransactionHistoryPage } from './pages/TransactionHistoryPage'
import { GlobalTransactionsPage } from './pages/GlobalTransactionsPage'
import { SyncPage } from './pages/SyncPage'

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30 * 1000, // 30s
      retry: 1,
      refetchOnWindowFocus: false,
    },
  },
})

function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>
        <Routes>
          <Route path="/login" element={<LoginPage />} />
          <Route
            element={
              <ProtectedRoute>
                <MainLayout />
              </ProtectedRoute>
            }
          >
            <Route path="/" element={<HoldingsPage />} />
            <Route path="/accounts" element={<AccountsPage />} />
            <Route path="/transactions" element={<GlobalTransactionsPage />} />
            <Route path="/sync" element={<SyncPage />} />
            <Route path="/holdings/new" element={<CreateHoldingPage />} />
            <Route path="/holdings/:id/edit" element={<EditHoldingPage />} />
            <Route
              path="/holdings/:id/transactions"
              element={<TransactionHistoryPage />}
            />
            <Route
              path="/holdings/:id/transactions/new"
              element={<CreateTransactionPage />}
            />
          </Route>
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </BrowserRouter>
    </QueryClientProvider>
  )
}

export default App
