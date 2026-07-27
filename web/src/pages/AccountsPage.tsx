import { useState } from 'react'
import {
  ChevronDownIcon,
  ChevronRightIcon,
  PencilIcon,
  PlusIcon,
  Trash2Icon,
} from 'lucide-react'
import {
  useAccounts,
  useCreateAccount,
  useCreatePortfolio,
  useDeleteAccount,
  useDeletePortfolio,
  usePortfolios,
  useUpdateAccount,
  useUpdatePortfolio,
} from '@/hooks/queries'
import type { Account, Portfolio } from '@/types/api'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Badge } from '@/components/ui/badge'
import {
  Card,
  CardContent,
} from '@/components/ui/card'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { showSuccess, showApiError } from '@/lib/toast'

const ACCOUNT_TYPES: Account['type'][] = ['Alipay', 'Tiantian', 'Broker', 'Other']
const ACCOUNT_TYPE_LABEL: Record<Account['type'], string> = {
  Alipay: '支付宝',
  Tiantian: '天天基金',
  Broker: '券商',
  Other: '其他',
}

export function AccountsPage() {
  const accountsQuery = useAccounts()
  const [expanded, setExpanded] = useState<Set<number>>(new Set())

  const toggle = (id: number) => {
    setExpanded((prev) => {
      const next = new Set(prev)
      if (next.has(id)) next.delete(id)
      else next.add(id)
      return next
    })
  }

  return (
    <div className="flex flex-col gap-4">
      <AccountTable
        accounts={accountsQuery.data ?? []}
        expanded={expanded}
        onToggle={toggle}
        loading={accountsQuery.isLoading}
      />
    </div>
  )
}

function AccountTable({
  accounts,
  expanded,
  onToggle,
  loading,
}: {
  accounts: Account[]
  expanded: Set<number>
  onToggle: (id: number) => void
  loading: boolean
}) {
  const [dialogOpen, setDialogOpen] = useState(false)
  const [editing, setEditing] = useState<Account | null>(null)
  const deleteAccount = useDeleteAccount()

  const onDelete = async (a: Account) => {
    if (!confirm(`确认删除账户 "${a.name}"？该账户下的组合也会一并删除。`)) return
    try {
      await deleteAccount.mutateAsync(a.id)
      showSuccess('账户已删除')
    } catch (err) {
      showApiError(err, '删除失败')
    }
  }

  return (
    <Card>
      <CardContent className="p-0">
        <div className="flex items-center justify-between p-3">
          <h2 className="text-base font-medium">账户</h2>
          <Button
            size="sm"
            onClick={() => {
              setEditing(null)
              setDialogOpen(true)
            }}
          >
            <PlusIcon className="size-4" />
            新增账户
          </Button>
        </div>
        {loading ? (
          <div className="p-4 text-center text-sm text-muted-foreground">
            加载中…
          </div>
        ) : accounts.length === 0 ? (
          <div className="p-4 text-center text-sm text-muted-foreground">
            暂无账户
          </div>
        ) : (
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead className="w-8" />
                <TableHead>名称</TableHead>
                <TableHead>类型</TableHead>
                <TableHead>创建时间</TableHead>
                <TableHead className="text-right">操作</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {accounts.map((a) => (
                <AccountRow
                  key={a.id}
                  account={a}
                  expanded={expanded.has(a.id)}
                  onToggle={() => onToggle(a.id)}
                  onEdit={() => {
                    setEditing(a)
                    setDialogOpen(true)
                  }}
                  onDelete={() => onDelete(a)}
                />
              ))}
            </TableBody>
          </Table>
        )}
      </CardContent>
      <AccountFormDialog
        open={dialogOpen}
        onOpenChange={setDialogOpen}
        editing={editing}
      />
    </Card>
  )
}

function AccountRow({
  account,
  expanded,
  onToggle,
  onEdit,
  onDelete,
}: {
  account: Account
  expanded: boolean
  onToggle: () => void
  onEdit: () => void
  onDelete: () => void
}) {
  return (
    <>
      <TableRow>
        <TableCell className="w-8">
          <button
            onClick={onToggle}
            className="flex size-6 items-center justify-center rounded hover:bg-muted"
            aria-label={expanded ? '收起' : '展开'}
          >
            {expanded ? (
              <ChevronDownIcon className="size-4" />
            ) : (
              <ChevronRightIcon className="size-4" />
            )}
          </button>
        </TableCell>
        <TableCell>{account.name}</TableCell>
        <TableCell>
          <Badge variant="outline">
            {ACCOUNT_TYPE_LABEL[account.type] ?? account.type}
          </Badge>
        </TableCell>
        <TableCell className="text-xs text-muted-foreground">
          {new Date(account.createdAt).toLocaleString('zh-CN')}
        </TableCell>
        <TableCell className="text-right">
          <div className="flex justify-end gap-1">
            <Button variant="ghost" size="icon-sm" onClick={onEdit}>
              <PencilIcon className="size-3.5" />
            </Button>
            <Button
              variant="ghost"
              size="icon-sm"
              onClick={onDelete}
              className="text-destructive"
            >
              <Trash2Icon className="size-3.5" />
            </Button>
          </div>
        </TableCell>
      </TableRow>
      {expanded && (
        <TableRow>
          <TableCell colSpan={5} className="bg-muted/30 p-3">
            <PortfolioList account={account} />
          </TableCell>
        </TableRow>
      )}
    </>
  )
}

function PortfolioList({ account }: { account: Account }) {
  const portfoliosQuery = usePortfolios(account.id)
  const portfolios = portfoliosQuery.data ?? []
  const [dialogOpen, setDialogOpen] = useState(false)
  const [editing, setEditing] = useState<Portfolio | null>(null)
  const deletePortfolio = useDeletePortfolio()

  const onDelete = async (p: Portfolio) => {
    if (!confirm(`确认删除组合 "${p.name}"？组合下的持仓也会被删除。`)) return
    try {
      await deletePortfolio.mutateAsync(p.id)
      showSuccess('组合已删除')
    } catch (err) {
      showApiError(err, '删除失败')
    }
  }

  return (
    <div className="flex flex-col gap-2">
      <div className="flex items-center justify-between">
        <h3 className="text-sm font-medium">组合（{account.name}）</h3>
        <Button
          size="xs"
          variant="outline"
          onClick={() => {
            setEditing(null)
            setDialogOpen(true)
          }}
        >
          <PlusIcon className="size-3.5" />
          新增组合
        </Button>
      </div>
      {portfoliosQuery.isLoading ? (
        <div className="text-xs text-muted-foreground">加载中…</div>
      ) : portfolios.length === 0 ? (
        <div className="text-xs text-muted-foreground">暂无组合</div>
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>名称</TableHead>
              <TableHead>说明</TableHead>
              <TableHead>创建时间</TableHead>
              <TableHead className="text-right">操作</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {portfolios.map((p) => (
              <TableRow key={p.id}>
                <TableCell>{p.name}</TableCell>
                <TableCell className="text-xs text-muted-foreground">
                  {p.description ?? '—'}
                </TableCell>
                <TableCell className="text-xs text-muted-foreground">
                  {new Date(p.createdAt).toLocaleString('zh-CN')}
                </TableCell>
                <TableCell className="text-right">
                  <div className="flex justify-end gap-1">
                    <Button
                      variant="ghost"
                      size="icon-sm"
                      onClick={() => {
                        setEditing(p)
                        setDialogOpen(true)
                      }}
                    >
                      <PencilIcon className="size-3.5" />
                    </Button>
                    <Button
                      variant="ghost"
                      size="icon-sm"
                      onClick={() => onDelete(p)}
                      className="text-destructive"
                    >
                      <Trash2Icon className="size-3.5" />
                    </Button>
                  </div>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
      <PortfolioFormDialog
        open={dialogOpen}
        onOpenChange={setDialogOpen}
        account={account}
        editing={editing}
      />
    </div>
  )
}

function AccountFormDialog({
  open,
  onOpenChange,
  editing,
}: {
  open: boolean
  onOpenChange: (v: boolean) => void
  editing: Account | null
}) {
  const [name, setName] = useState('')
  const [type, setType] = useState<Account['type']>('Alipay')
  const createMutation = useCreateAccount()
  const updateMutation = useUpdateAccount()

  return (
    <Dialog
      open={open}
      onOpenChange={(v) => {
        if (v) {
          if (editing) {
            setName(editing.name)
            setType(editing.type)
          } else {
            setName('')
            setType('Alipay')
          }
        }
        onOpenChange(v)
      }}
    >
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{editing ? '编辑账户' : '新增账户'}</DialogTitle>
          <DialogDescription>
            账户用于组织多个组合，例如支付宝账户下可以有多个组合。
          </DialogDescription>
        </DialogHeader>
        <div className="flex flex-col gap-3">
          <div className="flex flex-col gap-2">
            <Label htmlFor="account-name">名称</Label>
            <Input
              id="account-name"
              value={name}
              onChange={(e) => setName(e.target.value)}
              autoFocus
            />
          </div>
          <div className="flex flex-col gap-2">
            <Label>类型</Label>
            <Select
              value={type}
              onValueChange={(v) => setType(v as Account['type'])}
            >
              <SelectTrigger className="w-full">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {ACCOUNT_TYPES.map((t) => (
                  <SelectItem key={t} value={t}>
                    {ACCOUNT_TYPE_LABEL[t]}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)}>
            取消
          </Button>
          <Button
            disabled={!name.trim() || createMutation.isPending || updateMutation.isPending}
            onClick={async () => {
              try {
                if (editing) {
                  await updateMutation.mutateAsync({
                    id: editing.id,
                    body: { name: name.trim(), type },
                  })
                  showSuccess('账户已更新')
                } else {
                  await createMutation.mutateAsync({
                    name: name.trim(),
                    type,
                  })
                  showSuccess('账户已创建')
                }
                onOpenChange(false)
              } catch (err) {
                showApiError(err, '保存失败')
              }
            }}
          >
            保存
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

function PortfolioFormDialog({
  open,
  onOpenChange,
  account,
  editing,
}: {
  open: boolean
  onOpenChange: (v: boolean) => void
  account: Account
  editing: Portfolio | null
}) {
  const [name, setName] = useState('')
  const [description, setDescription] = useState('')
  const createMutation = useCreatePortfolio()
  const updateMutation = useUpdatePortfolio()

  return (
    <Dialog
      open={open}
      onOpenChange={(v) => {
        if (v) {
          if (editing) {
            setName(editing.name)
            setDescription(editing.description ?? '')
          } else {
            setName('')
            setDescription('')
          }
        }
        onOpenChange(v)
      }}
    >
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{editing ? '编辑组合' : `新增组合（${account.name}）`}</DialogTitle>
          <DialogDescription>
            组合是同一账户下的资金分组，可用于区分定投策略等。
          </DialogDescription>
        </DialogHeader>
        <div className="flex flex-col gap-3">
          <div className="flex flex-col gap-2">
            <Label htmlFor="portfolio-name">名称</Label>
            <Input
              id="portfolio-name"
              value={name}
              onChange={(e) => setName(e.target.value)}
              autoFocus
            />
          </div>
          <div className="flex flex-col gap-2">
            <Label htmlFor="portfolio-desc">说明（可选）</Label>
            <Input
              id="portfolio-desc"
              value={description}
              onChange={(e) => setDescription(e.target.value)}
            />
          </div>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)}>
            取消
          </Button>
          <Button
            disabled={!name.trim() || createMutation.isPending || updateMutation.isPending}
            onClick={async () => {
              try {
                if (editing) {
                  await updateMutation.mutateAsync({
                    id: editing.id,
                    body: { name: name.trim(), description: description.trim() || undefined },
                  })
                  showSuccess('组合已更新')
                } else {
                  await createMutation.mutateAsync({
                    accountId: account.id,
                    name: name.trim(),
                    description: description.trim() || undefined,
                  })
                  showSuccess('组合已创建')
                }
                onOpenChange(false)
              } catch (err) {
                showApiError(err, '保存失败')
              }
            }}
          >
            保存
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
