import { useState } from 'react'
import {
  PencilIcon,
  PlusIcon,
  Trash2Icon,
  ZapIcon,
} from 'lucide-react'
import {
  useCreateWebhook,
  useDeleteWebhook,
  useTestWebhook,
  useUpdateWebhook,
  useWebhooks,
} from '@/hooks/queries'
import type { WebhookConfig, WebhookPlatform } from '@/types/api'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Badge } from '@/components/ui/badge'
import { Switch } from '@/components/ui/switch'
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
import { showSuccess, showApiError, showError } from '@/lib/toast'

const PLATFORMS: WebhookPlatform[] = ['Telegram', 'DingTalk', 'WeCom', 'Feishu']
const PLATFORM_LABEL: Record<WebhookPlatform, string> = {
  Telegram: 'Telegram',
  DingTalk: '钉钉',
  WeCom: '企业微信',
  Feishu: '飞书',
}

export function WebhookSettingsPage() {
  const webhooksQuery = useWebhooks()
  const [dialogOpen, setDialogOpen] = useState(false)
  const [editing, setEditing] = useState<WebhookConfig | null>(null)
  const deleteWebhook = useDeleteWebhook()
  const testWebhook = useTestWebhook()

  const onDelete = async (w: WebhookConfig) => {
    if (!confirm(`确认删除 webhook "${w.name}"？`)) return
    try {
      await deleteWebhook.mutateAsync(w.id)
      showSuccess('已删除')
    } catch (err) {
      showApiError(err, '删除失败')
    }
  }

  const onTest = async (w: WebhookConfig) => {
    try {
      const res = await testWebhook.mutateAsync(w.id)
      if (res && typeof res === 'object' && 'message' in res) {
        showSuccess('测试推送已发送', String((res as { message?: string }).message ?? ''))
      } else {
        showSuccess('测试推送已发送')
      }
    } catch (err) {
      showApiError(err, '测试失败')
    }
  }

  return (
    <div className="flex flex-col gap-4">
      <Card>
        <CardContent className="p-0">
          <div className="flex items-center justify-between p-3">
            <h2 className="text-base font-medium">Webhook 通知配置</h2>
            <Button
              size="sm"
              onClick={() => {
                setEditing(null)
                setDialogOpen(true)
              }}
            >
              <PlusIcon className="size-4" />
              新增 Webhook
            </Button>
          </div>
          {webhooksQuery.isLoading ? (
            <div className="p-4 text-center text-sm text-muted-foreground">
              加载中…
            </div>
          ) : (webhooksQuery.data ?? []).length === 0 ? (
            <div className="p-4 text-center text-sm text-muted-foreground">
              暂无 Webhook 配置
            </div>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>名称</TableHead>
                  <TableHead>平台</TableHead>
                  <TableHead>URL</TableHead>
                  <TableHead>状态</TableHead>
                  <TableHead className="text-right">操作</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {(webhooksQuery.data ?? []).map((w) => (
                  <TableRow key={w.id}>
                    <TableCell>{w.name}</TableCell>
                    <TableCell>
                      <Badge variant="outline">
                        {PLATFORM_LABEL[w.platform] ?? w.platform}
                      </Badge>
                    </TableCell>
                    <TableCell className="max-w-[280px] truncate font-mono text-xs">
                      {w.url}
                    </TableCell>
                    <TableCell>
                      {w.enabled ? (
                        <Badge>启用</Badge>
                      ) : (
                        <Badge variant="secondary">停用</Badge>
                      )}
                    </TableCell>
                    <TableCell className="text-right">
                      <div className="flex justify-end gap-1">
                        <Button
                          variant="ghost"
                          size="icon-sm"
                          onClick={() => onTest(w)}
                          title="测试推送"
                          disabled={testWebhook.isPending}
                        >
                          <ZapIcon className="size-3.5" />
                        </Button>
                        <Button
                          variant="ghost"
                          size="icon-sm"
                          onClick={() => {
                            setEditing(w)
                            setDialogOpen(true)
                          }}
                        >
                          <PencilIcon className="size-3.5" />
                        </Button>
                        <Button
                          variant="ghost"
                          size="icon-sm"
                          onClick={() => onDelete(w)}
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
        </CardContent>
      </Card>

      <WebhookFormDialog
        open={dialogOpen}
        onOpenChange={setDialogOpen}
        editing={editing}
      />
    </div>
  )
}

function WebhookFormDialog({
  open,
  onOpenChange,
  editing,
}: {
  open: boolean
  onOpenChange: (v: boolean) => void
  editing: WebhookConfig | null
}) {
  const [name, setName] = useState('')
  const [url, setUrl] = useState('')
  const [secret, setSecret] = useState('')
  const [platform, setPlatform] = useState<WebhookPlatform>('Telegram')
  const [enabled, setEnabled] = useState(true)
  const createMutation = useCreateWebhook()
  const updateMutation = useUpdateWebhook()

  const handleSubmit = async () => {
    if (!name.trim()) {
      showError('请填写名称')
      return
    }
    if (!url.trim()) {
      showError('请填写 URL')
      return
    }
    try {
      const body = {
        name: name.trim(),
        url: url.trim(),
        secret: secret.trim() || undefined,
        platform,
        enabled,
      }
      if (editing) {
        await updateMutation.mutateAsync({ id: editing.id, body })
        showSuccess('已更新')
      } else {
        await createMutation.mutateAsync(body)
        showSuccess('已创建')
      }
      onOpenChange(false)
    } catch (err) {
      showApiError(err, '保存失败')
    }
  }

  return (
    <Dialog
      open={open}
      onOpenChange={(v) => {
        if (v) {
          if (editing) {
            setName(editing.name)
            setUrl(editing.url)
            setSecret(editing.secret ?? '')
            setPlatform(editing.platform)
            setEnabled(editing.enabled)
          } else {
            setName('')
            setUrl('')
            setSecret('')
            setPlatform('Telegram')
            setEnabled(true)
          }
        }
        onOpenChange(v)
      }}
    >
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{editing ? '编辑 Webhook' : '新增 Webhook'}</DialogTitle>
          <DialogDescription>
            配置补仓止盈提示推送到 IM 平台。
          </DialogDescription>
        </DialogHeader>
        <div className="flex flex-col gap-3">
          <div className="flex flex-col gap-2">
            <Label htmlFor="wh-name">名称</Label>
            <Input
              id="wh-name"
              value={name}
              onChange={(e) => setName(e.target.value)}
              autoFocus
            />
          </div>
          <div className="flex flex-col gap-2">
            <Label>平台</Label>
            <Select
              value={platform}
              onValueChange={(v) => setPlatform(v as WebhookPlatform)}
            >
              <SelectTrigger className="w-full">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {PLATFORMS.map((p) => (
                  <SelectItem key={p} value={p}>
                    {PLATFORM_LABEL[p]}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
          <div className="flex flex-col gap-2">
            <Label htmlFor="wh-url">URL</Label>
            <Input
              id="wh-url"
              value={url}
              onChange={(e) => setUrl(e.target.value)}
              placeholder="https://..."
            />
          </div>
          <div className="flex flex-col gap-2">
            <Label htmlFor="wh-secret">
              Secret{platform === 'Telegram' ? '（Telegram 用作 chat_id）' : '（可选）'}
            </Label>
            <Input
              id="wh-secret"
              value={secret}
              onChange={(e) => setSecret(e.target.value)}
            />
          </div>
          <div className="flex items-center justify-between">
            <Label htmlFor="wh-enabled">启用</Label>
            <Switch
              id="wh-enabled"
              checked={enabled}
              onCheckedChange={setEnabled}
            />
          </div>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)}>
            取消
          </Button>
          <Button
            disabled={
              !name.trim() ||
              !url.trim() ||
              createMutation.isPending ||
              updateMutation.isPending
            }
            onClick={handleSubmit}
          >
            保存
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
