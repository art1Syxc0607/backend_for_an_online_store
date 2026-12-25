import { createContext, useContext } from 'react'


export interface CurrentOrderItem {
    productId: number
    productName: string
    productImage?: string
    price: number
    quantity: number
}

interface CurrentOrderContextValue {
    items: CurrentOrderItem[]
    addItem: (item: CurrentOrderItem) => void
    removeItem: (productId: number) => void
    updateQuantity: (productId: number, quantity: number) => void
    clearOrder: () => void
    totalItems: number
    totalPrice: number
    isOpen: boolean
    openDrawer: () => void
    closeDrawer: () => void
    toggleDrawer: () => void
}

export const CurrentOrderContext = createContext<CurrentOrderContextValue | undefined>(undefined)

export function useCurrentOrder() {
    const context = useContext(CurrentOrderContext)
    if (!context) {
        throw new Error('useCurrentOrder must be used within CurrentOrderProvider')
    }
    return context
}