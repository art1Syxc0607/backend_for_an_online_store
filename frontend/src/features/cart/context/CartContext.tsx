import { useState, type ReactNode } from 'react'
import { CartContext } from './useCartDrawer'

export function CartProvider({ children }: { children: ReactNode }) {
    const [isOpen, setIsOpen] = useState(false)

    return (
        <CartContext.Provider
            value={{
                isOpen,
                openCart: () => setIsOpen(true),
                closeCart: () => setIsOpen(false),
                toggleCart: () => setIsOpen((v) => !v),
            }}
        >
            {children}
        </CartContext.Provider>
    )
}
