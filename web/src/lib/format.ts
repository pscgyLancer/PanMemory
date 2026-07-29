const currencyFmt = new Intl.NumberFormat('zh-CN', {
  style: 'currency',
  currency: 'CNY',
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
})

const numberFmt = new Intl.NumberFormat('zh-CN', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
})

export function formatCurrency(value: number | undefined | null): string {
  if (value == null || Number.isNaN(value)) return '—'
  return currencyFmt.format(value)
}

export function formatNumber(value: number | undefined | null, digits = 2): string {
  if (value == null || Number.isNaN(value)) return '—'
  return new Intl.NumberFormat('zh-CN', {
    minimumFractionDigits: digits,
    maximumFractionDigits: digits,
  }).format(value)
}

export function formatPercent(value: number | undefined | null): string {
  if (value == null || Number.isNaN(value)) return '—'
  const pct = value * 100
  const sign = pct > 0 ? '+' : ''
  return `${sign}${numberFmt.format(pct)}%`
}

export function colorClass(value: number | undefined | null): string {
  if (value == null || Number.isNaN(value) || value === 0) return 'text-muted-foreground'
  // 国内习惯：红涨绿跌
  return value > 0 ? 'text-red-600' : 'text-green-600'
}
