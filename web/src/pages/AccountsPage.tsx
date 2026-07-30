import { useState } from 'react'
import {
  PlusIcon,
  PencilIcon,
  Trash2Icon,
} from 'lucide-react'
import {
  useAccounts,
  useHoldings,
  useHoldingsCurrent,
  useCreateAccount,
  useUpdateAccount,
  useDeleteAccount,
} from '@/hooks/queries'
import { useAutoRefresh } from '@/hooks/useAutoRefresh'
import { RefreshControls } from '@/components/RefreshControls'
import {
  Card,
  CardContent,
  CardHeader,
  CardTitle,
} from '@/components/ui/card'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
} from '@/components/ui/dialog'
import {
  formatCurrency,
  colorClass,
} from '@/lib/format'
import { showSuccess, showApiError, showError } from '@/lib/toast'

export function AccountsPage() {
  const accountsQuery = useAccounts()
  const accounts = accountsQuery.data ?? []

  const holdingsQuery = useHoldings()
  const holdings = holdingsQuery.data ?? []
  const currentQuery = useHoldingsCurrent()
  const viewMap = new Map(
    (currentQuery.data ?? []).map((v) => [v.holdingId, v]),
  )

  // 按账户聚合
  const stats = (() => {
    const m: Record<number, { count: number; marketValue: number; pnlTotal: number }> = {}
    holdings.forEach((h) => {
      const v = viewMap.get(h.id)
      if (!m[h.accountId]) m[h.accountId] = { count: 0, marketValue: 0, pnlTotal: 0 }
      m[h.accountId].count += 1
      m[h.accountId].marketValue += v?.currentMarketValue ?? h.currentMarketValue
      m[h.accountId].pnlTotal += v?.pnlTotal ?? h.totalPnl
    })
    return m
  })()

  // 新增
  const createMutation = useCreateAccount()
  const [createOpen, setCreateOpen] = useState(false)
  const [newName, setNewName] = useState('')

  // 编辑
  const updateMutation = useUpdateAccount()
  const [editTarget, setEditTarget] = useState<{ id: number; name: string } | null>(null)

  // 删除
  const deleteMutation = useDeleteAccount()
  const { refresh } = useAutoRefresh()

  const handleCreate = async () => {
    const name = newName.trim()
    if (!name) {
      showError('账户名不能为空')
      return
    }
    try {
      await createMutation.mutateAsync({ name })
      showSuccess('账户已创建')
      setCreateOpen(false)
      setNewName('')
    } catch (err) {
      showApiError(err, '创建失败')
    }
  }

  const handleUpdate = async () => {
    if (!editTarget) return
    const name = editTarget.name.trim()
    if (!name) {
      showError('账户名不能为空')
      return
    }
    try {
      await updateMutation.mutateAsync({ id: editTarget.id, body: { name } })
      showSuccess('账户已更新')
      setEditTarget(null)
    } catch (err) {
      showApiError(err, '更新失败')
    }
  }

  const handleDelete = async (id: number, name: string) => {
    if ((stats[id]?.count ?? 0) > 0) {
      showError('该账户下仍有持仓，无法删除', '请先删除或迁移其下的持仓')
      return
    }
    if (!confirm(`确认删除账户「${name}」？`)) return
    try {
      await deleteMutation.mutateAsync(id)
      showSuccess('账户已删除')
    } catch (err) {
      showApiError(err, '删除失败')
    }
  }

  const loading = accountsQuery.isLoading

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-center">
        <h1 className="text-lg font-semibold">账户管理</h1>
        <div className="ml-auto flex items-center gap-2">
          <RefreshControls onRefresh={refresh} />
          <Button onClick={() => setCreateOpen(true)}>
            <PlusIcon className="size-4" />
            新增账户
          </Button>
        </div>
      </div>

      {loading ? (
        <div className="p-8 text-center text-sm text-muted-foreground">加载中…</div>
      ) : accounts.length === 0 ? (
        <div className="p-8 text-center text-sm text-muted-foreground">暂无账户</div>
      ) : (
        <div className="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3">
          {accounts.map((a) => {
            const s = stats[a.id] ?? { count: 0, marketValue: 0, pnlTotal: 0 }
            return (
              <Card key={a.id}>
                <CardHeader>
                  <div className="flex items-center justify-between">
                    <CardTitle className="text-base">{a.name}</CardTitle>
                    <div className="flex items-center gap-1">
                      <Button
                        variant="ghost"
                        size="icon-sm"
                        onClick={() => setEditTarget({ id: a.id, name: a.name })}
                      >
                        <PencilIcon className="size-3.5" />
                      </Button>
                      <Button
                        variant="ghost"
                        size="icon-sm"
                        onClick={() => handleDelete(a.id, a.name)}
                      >
                        <Trash2Icon className="size-3.5" />
                      </Button>
                    </div>
                  </div>
                </CardHeader>
                <CardContent className="flex flex-col gap-1 text-sm">
                  <div className="flex justify-between">
                    <span className="text-muted-foreground">持仓数量</span>
                    <span>{s.count}</span>
                  </div>
                  <div className="flex justify-between">
                    <span className="text-muted-foreground">总市值</span>
                    <span>{formatCurrency(s.marketValue)}</span>
                  </div>
                  <div className="flex justify-between">
                    <span className="text-muted-foreground">总收益</span>
                    <span className={colorClass(s.pnlTotal)}>
                      {formatCurrency(s.pnlTotal)}
                    </span>
                  </div>
                </CardContent>
              </Card>
            )
          })}
        </div>
      )}

      {/* 新增账户弹窗 */}
      <Dialog open={createOpen} onOpenChange={setCreateOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>新增账户</DialogTitle>
          </DialogHeader>
          <div className="flex flex-col gap-2">
            <Label htmlFor="accountName">账户名</Label>
            <Input
              id="accountName"
              value={newName}
              placeholder="如：主账户、定投账户"
              onChange={(e) => setNewName(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === 'Enter') handleCreate()
              }}
            />
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={() => setCreateOpen(false)}>
              取消
            </Button>
            <Button
              onClick={handleCreate}
              disabled={createMutation.isPending}
            >
              {createMutation.isPending ? '提交中…' : '保存'}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* 编辑账户弹窗 */}
      <Dialog
        open={editTarget !== null}
        onOpenChange={(open) => {
          if (!open) setEditTarget(null)
        }}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle>编辑账户</DialogTitle>
          </DialogHeader>
          {editTarget && (
            <div className="flex flex-col gap-2">
              <Label htmlFor="editAccountName">账户名</Label>
              <Input
                id="editAccountName"
                value={editTarget.name}
                onChange={(e) =>
                  setEditTarget({ ...editTarget, name: e.target.value })
                }
                onKeyDown={(e) => {
                  if (e.key === 'Enter') handleUpdate()
                }}
              />
            </div>
          )}
          <DialogFooter>
            <Button variant="outline" onClick={() => setEditTarget(null)}>
              取消
            </Button>
            <Button
              onClick={handleUpdate}
              disabled={updateMutation.isPending}
            >
              {updateMutation.isPending ? '提交中…' : '保存'}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}
