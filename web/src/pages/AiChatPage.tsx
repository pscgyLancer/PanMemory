import { useState } from 'react'
import ReactMarkdown from 'react-markdown'
import { SendIcon } from 'lucide-react'
import { useAiChat, useAiAdvice, useAiReview } from '@/hooks/queries'
import { showApiError } from '@/lib/toast'
import { Tabs, TabsList, TabsTrigger, TabsContent } from '@/components/ui/tabs'
import { Button } from '@/components/ui/button'
import { Textarea } from '@/components/ui/textarea'
import {
  Card,
  CardContent,
} from '@/components/ui/card'

type ChatMessage = {
  role: 'user' | 'assistant'
  content: string
}

export function AiChatPage() {
  return (
    <div className="flex flex-col gap-4">
      <h1 className="text-lg font-semibold">AI 助手</h1>
      <Tabs defaultValue="chat">
        <TabsList>
          <TabsTrigger value="chat">对话</TabsTrigger>
          <TabsTrigger value="advice">操作建议</TabsTrigger>
          <TabsTrigger value="review">每日复盘</TabsTrigger>
        </TabsList>
        <TabsContent value="chat">
          <ChatTab />
        </TabsContent>
        <TabsContent value="advice">
          <AdviceTab />
        </TabsContent>
        <TabsContent value="review">
          <ReviewTab />
        </TabsContent>
      </Tabs>
    </div>
  )
}

function ChatTab() {
  const [messages, setMessages] = useState<ChatMessage[]>([])
  const [input, setInput] = useState('')
  const chat = useAiChat()

  const send = async () => {
    const text = input.trim()
    if (!text || chat.isPending) return
    const next: ChatMessage[] = [...messages, { role: 'user', content: text }]
    setMessages(next)
    setInput('')
    try {
      const res = await chat.mutateAsync(text)
      setMessages([...next, { role: 'assistant', content: res.reply }])
    } catch (err) {
      showApiError(err, 'AI 调用失败')
    }
  }

  const handleKeyDown = (e: React.KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault()
      send()
    }
  }

  return (
    <Card>
      <CardContent className="flex h-[60vh] flex-col gap-3 p-4">
        <div className="flex-1 space-y-3 overflow-y-auto">
          {messages.length === 0 && (
            <div className="flex h-full items-center justify-center text-sm text-muted-foreground">
              有什么想问的？比如「我目前持仓如何？」
            </div>
          )}
          {messages.map((m, i) => (
            <div
              key={i}
              className={
                m.role === 'user'
                  ? 'flex justify-end'
                  : 'flex justify-start'
              }
            >
              <div
                className={
                  m.role === 'user'
                    ? 'max-w-[80%] rounded-lg bg-primary px-3 py-2 text-primary-foreground'
                    : 'max-w-[80%] rounded-lg bg-muted px-3 py-2'
                }
              >
                {m.role === 'assistant' ? (
                  <div className="prose prose-sm max-w-none dark:prose-invert">
                    <ReactMarkdown>{m.content}</ReactMarkdown>
                  </div>
                ) : (
                  <span className="whitespace-pre-wrap text-sm">{m.content}</span>
                )}
              </div>
            </div>
          ))}
          {chat.isPending && (
            <div className="flex justify-start">
              <div className="rounded-lg bg-muted px-3 py-2 text-sm text-muted-foreground">
                AI 思考中...
              </div>
            </div>
          )}
        </div>
        <div className="flex gap-2">
          <Textarea
            value={input}
            placeholder="输入消息，Enter 发送，Shift+Enter 换行"
            onChange={(e) => setInput(e.target.value)}
            onKeyDown={handleKeyDown}
            className="min-h-10 resize-none"
            rows={2}
          />
          <Button
            onClick={send}
            disabled={chat.isPending || !input.trim()}
            className="self-end"
          >
            <SendIcon className="size-4" />
            发送
          </Button>
        </div>
      </CardContent>
    </Card>
  )
}

function AdviceTab() {
  const [reply, setReply] = useState('')
  const advice = useAiAdvice()

  const run = async () => {
    try {
      const res = await advice.mutateAsync()
      setReply(res.reply)
    } catch (err) {
      showApiError(err, '获取操作建议失败')
    }
  }

  return (
    <Card>
      <CardContent className="flex flex-col gap-3 p-4">
        <div className="flex items-center">
          <span className="text-sm text-muted-foreground">
            基于当前持仓，AI 给出今日操作建议
          </span>
          <Button
            onClick={run}
            disabled={advice.isPending}
            className="ml-auto"
          >
            {advice.isPending ? '生成中...' : '获取今日操作建议'}
          </Button>
        </div>
        {advice.isPending && !reply && (
          <div className="rounded-lg bg-muted px-3 py-2 text-sm text-muted-foreground">
            AI 思考中...
          </div>
        )}
        {reply && (
          <div className="prose prose-sm max-w-none dark:prose-invert rounded-lg bg-muted p-3">
            <ReactMarkdown>{reply}</ReactMarkdown>
          </div>
        )}
      </CardContent>
    </Card>
  )
}

function ReviewTab() {
  const [reply, setReply] = useState('')
  const review = useAiReview()

  const run = async () => {
    try {
      const res = await review.mutateAsync()
      setReply(res.reply)
    } catch (err) {
      showApiError(err, '生成每日复盘失败')
    }
  }

  return (
    <Card>
      <CardContent className="flex flex-col gap-3 p-4">
        <div className="flex items-center">
          <span className="text-sm text-muted-foreground">
            基于今日持仓盈亏，AI 做每日复盘
          </span>
          <Button
            onClick={run}
            disabled={review.isPending}
            className="ml-auto"
          >
            {review.isPending ? '生成中...' : '生成每日复盘'}
          </Button>
        </div>
        {review.isPending && !reply && (
          <div className="rounded-lg bg-muted px-3 py-2 text-sm text-muted-foreground">
            AI 思考中...
          </div>
        )}
        {reply && (
          <div className="prose prose-sm max-w-none dark:prose-invert rounded-lg bg-muted p-3">
            <ReactMarkdown>{reply}</ReactMarkdown>
          </div>
        )}
      </CardContent>
    </Card>
  )
}
