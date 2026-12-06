import { useMutation, useMutationState, useQuery, useQueryClient } from '@tanstack/react-query'
import {
    sendMessage,
    getConversations,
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
        mutationFn: ({ sessionId, title }: { sessionId: string; title: string }) =>
            changeTitle(sessionId, title),
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: CONVERSATIONS_QUERY.queryKey })
        },
    })

    const deleteMutation = useMutation({
        mutationFn: (sessionId: string) => deleteConversation(sessionId),
        onSuccess: () => {
            queryClient.invalidateQueries({ queryKey: CONVERSATIONS_QUERY.queryKey })
        },
    })

    return {
        sendMessage: sendMutation.mutateAsync,

        renameConversation: renameMutation.mutateAsync,
        isRenaming: renameMutation.isPending,

        deleteConversation: deleteMutation.mutateAsync,
        isDeleting: deleteMutation.isPending,
    }
}
