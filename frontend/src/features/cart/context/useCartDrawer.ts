import { createContext, useContext } from 'react'


interface CartContextValue {
    isOpen: boolean
    openCart: () => void
    closeCart: () => void
    toggleCart: () => void
}

export const CartContext = createContext<CartContextValue | undefined>(undefined)

export function useCartDrawer() {
    const context = useContext(CartContext)
    if (!context) {
        throw new Error('useCartDrawer must be used within CartProvider')
    }
    return context
}