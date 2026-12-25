import { useEffect, useRef, useState } from 'react'
import { isAxiosError } from 'axios'
import { useAgentStatus, useBusySessions, useConversations, useConversation, useChatActions, usePendingChatMessage } from '../hooks/useChat'
import ConversationSidebar from './ConversationSidebar'
import ChatMessageBubble from './ChatMessageBubble'
import type { ChatMessageDto } from '../api/agentApi'

interface Props {
    onClose: () => void
    onDragStart: (e: React.MouseEvent) => void
}

interface ActiveChat {
    key: string
    sessionId?: string
}

interface Composer {
    text: string
    error?: string
}

function createDraft(): ActiveChat {
    return { key: `draft:${crypto.randomUUID()}` }
}

export default function AIChatWindow({ onClose, onDragStart }: Props) {
    const [sidebarOpen, setSidebarOpen] = useState(false)
    const [activeChat, setActiveChat] = useState(createDraft)
    const [composers, setComposers] = useState<Record<string, Composer>>({})
    const sendingKeys = useRef(new Set<string>())
    const messagesEndRef = useRef<HTMLDivElement>(null)

    const { data: conversations = [] } = useConversations()
    const { data: currentConversation, isLoading: loadingConversation } =
        useConversation(activeChat.sessionId)
    const { sendMessage } = useChatActions()
    const pendingMessage = usePendingChatMessage(activeChat.key)
    const isSending = pendingMessage !== undefined
    const status = useAgentStatus()
    const busy = useBusySessions()
    const disabled = !status.data?.available || isSending || busy.has(activeChat.key)
    const input = composers[activeChat.key]?.text ?? ''
    const error = composers[activeChat.key]?.error

    const serverMessages = currentConversation?.messages ?? []
    const allMessages = pendingMessage ? [...serverMessages, pendingMessage] : serverMessages

    useEffect(() => {
        messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' })
    }, [activeChat.key, allMessages.length, isSending])

    const updateInput = (text: string) => {
        setComposers((current) => ({ ...current, [activeChat.key]: { text } }))
    }

    const handleSend = async () => {
        const { key: chatKey, sessionId } = activeChat
        const text = input.trim()
        if (!text || disabled || sendingKeys.current.has(chatKey)) return

        sendingKeys.current.add(chatKey)
        updateInput('')
        const message: ChatMessageDto = { role: 'User', text, createdAt: new Date().toISOString() }

        try {
            const response = await sendMessage({ chatKey, sessionId, message })
            if (!sessionId) {
                setActiveChat((current) => current.key === chatKey
                    ? { key: response.sessionId, sessionId: response.sessionId }
                    : current)
            }
        } catch (error) {
            const errorText = isAxiosError<{ error?: string }>(error)
                ? error.response?.data?.error
                : undefined
            setComposers((current) => ({
                ...current,
                [chatKey]: { text, error: errorText ?? 'Не удалось отправить сообщение. Попробуйте ещё раз.' },
            }))
        } finally {
            sendingKeys.current.delete(chatKey)
        }
    }

    const handleKeyDown = (e: React.KeyboardEvent<HTMLTextAreaElement>) => {
        if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) {
            e.preventDefault()
            void handleSend()
        }
    }

    const handleSelectConversation = (sessionId: string) => {
        setActiveChat({ key: sessionId, sessionId })
        setSidebarOpen(false)
    }

    const handleNewChat = () => {
        setActiveChat(createDraft())
        setSidebarOpen(false)
    }

    return (
        <div className="flex h-full w-full">
            <ConversationSidebar
                isOpen={sidebarOpen}
                conversations={conversations}
                activeSessionId={activeChat.sessionId}
                onSelect={handleSelectConversation}
                onNewChat={handleNewChat}
                onClose={() => setSidebarOpen(false)}
            />

            <div className="flex-1 flex flex-col min-w-0">
                {/* Header */}
                <div
                    onMouseDown={onDragStart}
                    className="flex items-center justify-between px-3 py-2 border-b bg-gradient-to-r from-blue-500 to-purple-600 text-white cursor-move select-none"
                >
                    <div className="flex items-center gap-2">
                        <button
                            onClick={() => setSidebarOpen((v) => !v)}
                            className="p-1.5 hover:bg-white/20 rounded transition cursor-pointer"
                        >
                            <svg className="w-5 h-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                                <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M4 6h16M4 12h16M4 18h16" />
                            </svg>
                        </button>

                        <span className="text-xl">🤖</span>
                        <div className="min-w-0">
                            <div className="font-bold text-sm truncate">
                                {currentConversation?.title || 'AI Ассистент'}
                            </div>
                            <div className="text-xs opacity-80">
                                {allMessages.length > 0
                                    ? `${allMessages.length} сообщений`
                                    : 'Онлайн'}
                            </div>
                        </div>
                    </div>

                    <button
                        onClick={onClose}
                        className="p-1.5 hover:bg-white/20 rounded transition cursor-pointer"
                    >
                        <svg className="w-5 h-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                            <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M6 18L18 6M6 6l12 12" />
                        </svg>
                    </button>
                </div>

                {/* ✅ Messages */}
                <div className="flex-1 overflow-y-auto p-3 space-y-3 bg-gray-50">
                    {/* ✅ Заставка — ТОЛЬКО если НЕТ ни серверных, ни локальных */}
                    {allMessages.length === 0 && !loadingConversation ? (
                        <div className="text-center py-8">
                            <div className="text-5xl mb-3">👋</div>
                            <h3 className="font-bold mb-1">Привет! Я AI Ассистент</h3>
                            <p className="text-sm text-gray-500 max-w-xs mx-auto">
                                Могу найти товары по названию, категории и цене.
                            </p>
                            <div className="mt-4 space-y-2 max-w-xs mx-auto">
                                {[
                                    'Какие есть смартфоны?',
                                    'Покажи ноутбуки до 100000 ₽',
                                    'Что купить в подарок?',
                                ].map((hint) => (
                                    <button
                                        key={hint}
                                        disabled={disabled}
                                        onClick={() => updateInput(hint)}
                                        className="w-full text-left text-sm px-3 py-2 bg-white border rounded-lg hover:border-blue-500 hover:bg-blue-50 transition"
                                    >
                                        💡 {hint}
                                    </button>
                                ))}
                            </div>
                        </div>
                    ) : (
                        <>
                            {allMessages.map((msg, idx) => (
                                <ChatMessageBubble key={idx} message={msg} />
                            ))}

                            {/* ✅ Анимация ожидания ответа */}
                            {isSending && (
                                <div className="flex justify-start">
                                    <div className="bg-white border rounded-2xl rounded-bl-sm px-4 py-3 shadow-sm">
                                        <div className="flex gap-1 items-center">
                                            <span
                                                className="w-2 h-2 bg-gray-400 rounded-full animate-bounce"
                                                style={{ animationDelay: '0ms' }}
                                            />
                                            <span
                                                className="w-2 h-2 bg-gray-400 rounded-full animate-bounce"
                                                style={{ animationDelay: '150ms' }}
                                            />
                                            <span
                                                className="w-2 h-2 bg-gray-400 rounded-full animate-bounce"
                                                style={{ animationDelay: '300ms' }}
                                            />
                                        </div>
                                    </div>
                                </div>
                            )}
                        </>
                    )}
                    <div ref={messagesEndRef} />
                </div>

                {/* Input */}
                <div className="border-t p-2 bg-white">
                    {!status.isPending && !status.data?.available && (
                        <p role="status" className="mb-2 text-sm text-gray-600">
                            ИИ-помощник сейчас недоступен. Вы можете просматривать историю диалогов.
                        </p>
                    )}
                    {error && <p role="alert" className="mb-2 text-sm text-red-600">{error}</p>}
                    <div className="flex items-end gap-2">
                        <textarea
                            value={input}
                            onChange={(e) => updateInput(e.target.value)}
                            onKeyDown={handleKeyDown}
                            placeholder="Напишите сообщение..."
                            rows={1}
                            disabled={disabled}
                            className="flex-1 px-3 py-2 border rounded-lg resize-none focus:outline-none focus:ring-2 focus:ring-blue-500 text-sm max-h-24"
                            style={{ minHeight: '40px' }}
                        />
                        <button
                            type="button"
                            aria-label="Отправить сообщение"
                            onClick={handleSend}
                            disabled={!input.trim() || disabled}
                            className="p-2 bg-blue-500 text-white rounded-lg hover:bg-blue-600 disabled:opacity-50 disabled:cursor-not-allowed transition"
                        >
                            <svg className="w-5 h-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                                <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M12 19l9 2-9-18-9 18 9-2zm0 0v-8" />
                            </svg>
                        </button>
                    </div>
                </div>
            </div>
        </div>
    )
}
