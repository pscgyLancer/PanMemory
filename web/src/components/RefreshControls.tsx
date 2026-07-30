import { RefreshCwIcon } from 'lucide-react'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { Button } from '@/components/ui/button'
import { useRefreshStore } from '@/stores/refresh'

const OPTIONS: { ms: number; label: string }[] = [
  { ms: 0, label: 'Off' },
  { ms: 5000, label: '5s' },
  { ms: 10_000, label: '10s' },
  { ms: 30_000, label: '30s' },
  { ms: 60_000, label: '1m' },
  { ms: 300_000, label: '5m' },
]

const MS_BY_LABEL = Object.fromEntries(OPTIONS.map((o) => [o.label, o.ms]))
const LABEL_BY_MS = Object.fromEntries(OPTIONS.map((o) => [o.ms, o.label]))

export function RefreshControls({ onRefresh }: { onRefresh: () => void }) {
  const interval = useRefreshStore((s) => s.interval)
  const setInterval = useRefreshStore((s) => s.setInterval)

  return (
    <div className="flex items-center gap-1">
      <Button
        variant="outline"
        size="sm"
        onClick={onRefresh}
        title="刷新"
      >
        <RefreshCwIcon className="size-4" />
      </Button>
      <Select
        value={LABEL_BY_MS[interval] ?? '30s'}
        onValueChange={(v: string | null) =>
          v != null && v in MS_BY_LABEL && setInterval(MS_BY_LABEL[v])
        }
      >
        <SelectTrigger size="sm" className="min-w-16">
          <SelectValue />
        </SelectTrigger>
        <SelectContent>
          {OPTIONS.map((o) => (
            <SelectItem key={o.label} value={o.label}>
              {o.label}
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
    </div>
  )
}
