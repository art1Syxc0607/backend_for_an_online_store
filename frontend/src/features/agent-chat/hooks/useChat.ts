import { useMutation, useMutationState, useQuery, useQueryClient } from '@tanstack/react-query'
import {
    sendMessage,
    getConversations,
    getAgentStatus,
    getConversation,
    changeTitle,
    deleteConversation,
} from '../api/agentApi'
import type { ChatMessageDto } from '../api/agentApi'

const CONVERSATIONS_QUERY = { queryKey: ['agent', 'conversations'], queryFn: getConversations }
const SEND_MESSAGE_KEY = ['agent', 'send-message']

interface SendMessageVariables {
    chatKey: string
    sessionId?: string
    message: ChatMessageDto
}

export function useAgentStatus() {
    return useQuery({ queryKey: ['agent', 'status'], queryFn: getAgentStatus, retry: false })
}

export function useBusySessions() {
    const sessions = useMutationState({
        filters: { mutationKey: ['agent'], status: 'pending' },
        select: ({ state }) => (state.variables as { sessionId?: string })?.sessionId,
    })
    return new Set(sessions)
}

export function useConversations() {
    return useQuery(CONVERSATIONS_QUERY)
}

export function usePendingChatMessage(chatKey: string) {
    const pending = useMutationState({
        filters: {
            mutationKey: SEND_MESSAGE_KEY,
            exact: true,
            status: 'pending',
        },
        select: (mutation) => mutation.state.variables as SendMessageVariables | undefined,
    })

    return pending.find((send) => send?.chatKey === chatKey)?.message
}

export function useConversation(sessionId?: string) {
    return useQuery({
        queryKey: ['agent', 'conversation', sessionId],
        queryFn: () => getConversation(sessionId!),
        enabled: !!sessionId,
    })
}

export function useChatActions() {
    const queryClient = useQueryClient()

    const sendMutation = useMutation({
        mutationKey: SEND_MESSAGE_KEY,
        mutationFn: async ({ message, sessionId }: SendMessageVariables) => {
            // The first conversation lookup establishes the guest cookie.
            // Concurrent sends share that lookup through the query cache.
            await queryClient.ensureQueryData(CONVERSATIONS_QUERY)
            return sendMessage(message.text, sessionId)
        },
        onSuccess: ({ sessionId }) => {
            void queryClient.invalidateQueries({ queryKey: CONVERSATIONS_QUERY.queryKey })
            void queryClient.invalidateQueries({ queryKey: ['agent', 'conversation', sessionId] })
        },
    })

    const renameMutation = useMutation({
        mutationKey: ['agent', 'rename'],
        mutationFn: ({ sessionId, title }: { sessionId: string; title: string }) =>
            changeTitle(sessionId, title),
        onSuccess: (_, { sessionId }) => {
            void queryClient.invalidateQueries({ queryKey: CONVERSATIONS_QUERY.queryKey })
            void queryClient.invalidateQueries({ queryKey: ['agent', 'conversation', sessionId] })
        },
    })

    const deleteMutation = useMutation({
        mutationKey: ['agent', 'delete'],
        mutationFn: ({ sessionId }: { sessionId: string }) => deleteConversation(sessionId),
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: CONVERSATIONS_QUERY.queryKey })
        },
    })

    return {
        sendMessage: sendMutation.mutateAsync,

        renameConversation: renameMutation.mutateAsync,
        isRenaming: renameMutation.isPending,

        deleteConversation: (sessionId: string) => deleteMutation.mutateAsync({ sessionId }),
        isDeleting: deleteMutation.isPending,
    }
}
