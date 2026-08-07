import { PortfolioSummary } from '@/components/PortfolioSummary'
import { HoldingsPage } from './HoldingsPage'

export function FundsPage() {
  return (
    <div className="flex flex-col gap-4">
      <PortfolioSummary />
      <HoldingsPage />
    </div>
  )
}
