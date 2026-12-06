import { useMutation, useQueryClient } from '@tanstack/react-query'
import { payDemoOrder, receiveOrder, cancelOrder } from '../api/orderApi'

export function useOrderActions() {
    const queryClient = useQueryClient()

    // ✅ Общая функция инвалидации
    const invalidateAll = (orderId: number) => {
        return Promise.all([
            queryClient.invalidateQueries({ queryKey: ['order-history'] }),
            queryClient.invalidateQueries({ queryKey: ['order', orderId] }),
        ])
    }

    // ✅ Оплатить
    const payMutation = useMutation({
        mutationFn: payDemoOrder,
        onSuccess: (_, orderId) => invalidateAll(orderId),
    })

    // ✅ Получить
    const receiveMutation = useMutation({
        mutationFn: (orderId: number) => receiveOrder(orderId),
        onSuccess: (_, orderId) => {
            invalidateAll(orderId)
        },
    })

    // ✅ Отменить
    const cancelMutation = useMutation({
        mutationFn: (orderId: number) => cancelOrder(orderId),
        onSuccess: (_, orderId) => {
            invalidateAll(orderId)
        },
    })

    return {
        payOrder: payMutation.mutateAsync,
        isPaying: payMutation.isPending,

        receiveOrder: receiveMutation.mutateAsync,
        isReceiving: receiveMutation.isPending,

        cancelOrder: cancelMutation.mutateAsync,
        isCancelling: cancelMutation.isPending,
    }
}