import { useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useAccounts, useSyncParse, useSyncApply } from '@/hooks/queries'
import type { SyncApplyItem, SyncApplyResult, SyncParseItem } from '@/types/api'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Button } from '@/components/ui/button'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { Switch } from '@/components/ui/switch'
import { Badge } from '@/components/ui/badge'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { formatCurrency, colorClass } from '@/lib/format'

type PreviewItem = SyncParseItem & { enabled: boolean }

export function SyncPage() {
  const navigate = useNavigate()
  const accountsQuery = useAccounts()
  const parseMutation = useSyncParse()
  const applyMutation = useSyncApply()

  const [accountId, setAccountId] = useState<string>('')
  const [file, setFile] = useState<File | null>(null)
  const [previewUrl, setPreviewUrl] = useState<string | null>(null)
  const [items, setItems] = useState<PreviewItem[]>([])
  const [applied, setApplied] = useState<SyncApplyResult | null>(null)
  const fileInputRef = useRef<HTMLInputElement>(null)

  const handleFile = (f: File | null) => {
    setFile(f)
    setItems([])
    setApplied(null)
    if (previewUrl) URL.revokeObjectURL(previewUrl)
    setPreviewUrl(f ? URL.createObjectURL(f) : null)
  }

  const handleParse = () => {
    if (!file || !accountId) return
    setApplied(null)
    parseMutation.mutate(
      { file, accountId: Number(accountId) },
      {
        onSuccess: (data) =>
          setItems(data.items.map((it) => ({ ...it, enabled: true }))),
      },
    )
  }

  const toggleItem = (index: number) => {
    setItems((prev) =>
      prev.map((it, i) => (i === index ? { ...it, enabled: !it.enabled } : it)),
    )
  }

  const handleApply = () => {
    if (!accountId) return
    const applyItems: SyncApplyItem[] = items.map((it) => ({
      fundCode: it.fundCode,
      fundName: it.fundName,
      marketValue: it.marketValue,
      pnl: it.pnl,
      holdingId: it.holdingId,
      action: it.enabled ? (it.exists ? 'update' : 'create') : 'skip',
    }))
    applyMutation.mutate(
      { accountId: Number(accountId), items: applyItems },
      { onSuccess: (res) => setApplied(res) },
    )
  }

  const enabledCount = items.filter((it) => it.enabled).length
  const accounts = accountsQuery.data ?? []

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-center gap-2">
        <h1 className="text-lg font-semibold">截图同步持仓</h1>
        <span className="text-xs text-muted-foreground">
          上传持仓截图，AI 识别后批量更新 / 新建持仓
        </span>
      </div>

      <Card>
        <CardHeader className="pb-3">
          <CardTitle className="text-sm">第一步：选择账户并上传截图</CardTitle>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <div className="flex flex-wrap items-end gap-4">
            <div className="flex flex-col gap-1.5">
              <span className="text-sm font-medium">目标账户</span>
              <Select value={accountId} onValueChange={(v) => setAccountId(v as string)}>
                <SelectTrigger className="w-48">
                  <SelectValue placeholder="选择账户" />
                </SelectTrigger>
                <SelectContent>
                  {accounts.map((a) => (
                    <SelectItem key={a.id} value={String(a.id)}>
                      {a.name}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>

            <input
              ref={fileInputRef}
              type="file"
              accept="image/*"
              className="hidden"
              onChange={(e) => handleFile(e.target.files?.[0] ?? null)}
            />
            <Button
              variant="outline"
              onClick={() => fileInputRef.current?.click()}
            >
              {file ? file.name : '选择截图…'}
            </Button>

            <Button
              onClick={handleParse}
              disabled={!file || !accountId || parseMutation.isPending}
            >
              {parseMutation.isPending ? 'AI 解析中…' : '解析截图'}
            </Button>
          </div>

          {parseMutation.isError && (
            <p className="text-sm text-destructive">
              解析失败：{(parseMutation.error as Error).message}
            </p>
          )}

          {previewUrl && (
            <img
              src={previewUrl}
              alt="持仓截图预览"
              className="max-h-64 rounded-md border object-contain"
            />
          )}
        </CardContent>
      </Card>

      {items.length > 0 && (
        <Card>
          <CardHeader className="pb-3">
            <div className="flex items-center justify-between">
              <CardTitle className="text-sm">
                第二步：确认解析结果（已选 {enabledCount}/{items.length}）
              </CardTitle>
              <Button
                onClick={handleApply}
                disabled={enabledCount === 0 || applyMutation.isPending}
              >
                {applyMutation.isPending ? '应用中…' : `应用 ${enabledCount} 条`}
              </Button>
            </div>
          </CardHeader>
          <CardContent className="p-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead className="w-12">选</TableHead>
                  <TableHead>基金</TableHead>
                  <TableHead>状态</TableHead>
                  <TableHead className="text-right">持有金额</TableHead>
                  <TableHead className="text-right">持有收益</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {items.map((it, i) => (
                  <TableRow key={`${it.fundCode}-${i}`}>
                    <TableCell>
                      <Switch
                        checked={it.enabled}
                        onCheckedChange={() => toggleItem(i)}
                      />
                    </TableCell>
                    <TableCell>
                      <div className="flex flex-col">
                        <span className="text-sm">{it.fundName || '—'}</span>
                        <span className="font-mono text-xs text-muted-foreground">
                          {it.fundCode || '代码未识别'}
                        </span>
                      </div>
                    </TableCell>
                    <TableCell>
                      {it.exists ? (
                        <Badge variant="secondary">更新已有</Badge>
                      ) : (
                        <Badge variant="default">新建</Badge>
                      )}
                    </TableCell>
                    <TableCell className="text-right">
                      {formatCurrency(it.marketValue)}
                    </TableCell>
                    <TableCell
                      className={`text-right ${colorClass(it.pnl)}`}
                    >
                      {formatCurrency(it.pnl)}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}

      {applied && (
        <Card>
          <CardContent className="flex flex-col gap-2 pt-6">
            <p className="text-sm">
              同步完成：更新 {applied.updated} 条，新建 {applied.created} 条
              {applied.skipped > 0 ? `，跳过 ${applied.skipped} 条` : ''}
            </p>
            {applied.errors.length > 0 && (
              <ul className="list-inside list-disc text-sm text-destructive">
                {applied.errors.map((e, i) => (
                  <li key={i}>{e}</li>
                ))}
              </ul>
            )}
            <div>
              <Button variant="outline" onClick={() => navigate('/holdings')}>
                查看持仓
              </Button>
            </div>
          </CardContent>
        </Card>
      )}
    </div>
  )
}
