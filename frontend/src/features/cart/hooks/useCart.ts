import { isAxiosError } from 'axios'
import { useIsMutating, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
    getCart,
    addToCart,
    updateQuantity as updateQuantityApi,
    removeFromCart,
    clearCart,
} from '../api/cartApi'
import { useAuth } from '@/features/auth/hooks/useAuth'

const CART_QUERY_KEY = ['cart']
export const CART_WRITE_KEY = ['cart', 'write']

export function cartError(error: unknown) {
    if (isAxiosError(error)) {
        if (error.response?.status === 409)
            return 'Корзина изменилась в другом запросе. Проверьте её содержимое перед повтором.'
        if (typeof error.response?.data?.error === 'string') return error.response.data.error
    }
    return 'Не удалось изменить корзину. Попробуйте ещё раз.'
}

export function useCart() {
    const queryClient = useQueryClient()
    const { isAuthenticated } = useAuth()

    const cartQuery = useQuery({
        queryKey: CART_QUERY_KEY,
        queryFn: getCart,
        enabled: isAuthenticated,
    })

    const isUpdating = useIsMutating({ mutationKey: CART_WRITE_KEY }) > 0
    const refresh = () => queryClient.invalidateQueries({ queryKey: CART_QUERY_KEY })
    const mutation = useMutation({
        mutationKey: CART_WRITE_KEY,
        mutationFn: (operation: () => Promise<void>) => operation(),
        retry: false,
        onSuccess: refresh,
        onError: (error) => {
            if (isAxiosError(error) && error.response?.status === 409) return refresh()
        },
    })

    // Check synchronously as well, before React has rendered disabled controls.
    const write = (operation: () => Promise<void>, onSuccess?: () => void) => {
        if (!queryClient.isMutating({ mutationKey: CART_WRITE_KEY }))
            mutation.mutate(operation, { onSuccess })
    }

    return {
        cart: cartQuery.data,
        isLoading: cartQuery.isLoading,
        error: cartQuery.error,
        writeError: mutation.error ? cartError(mutation.error) : null,
        resetError: mutation.reset,
        isUpdating,
        addToCart: (productId: number, quantity: number, onSuccess: () => void) =>
            write(() => addToCart(productId, quantity), onSuccess),
        updateQuantity: (productId: number, quantity: number) =>
            write(() => updateQuantityApi(productId, quantity)),
        removeFromCart: (productId: number) => write(() => removeFromCart(productId)),
        clearCart: () => write(clearCart),
    }
}
