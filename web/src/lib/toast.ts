import { toast } from '@/components/ui/toast'

export function showToast(
  message: string,
  type: 'success' | 'error' | 'warning' | 'info' = 'info',
  description?: string,
) {
  toast.add({
    title: message,
    description,
    type,
    timeout: 4000,
  })
}

export function showSuccess(message: string, description?: string) {
  showToast(message, 'success', description)
}

export function showError(message: string, description?: string) {
  showToast(message, 'error', description)
}

export function showApiError(err: unknown, fallback = '操作失败') {
  const msg = err instanceof Error ? err.message : String(err)
  showError(fallback, msg)
}
