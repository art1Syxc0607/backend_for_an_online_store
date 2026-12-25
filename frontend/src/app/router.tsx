import { createBrowserRouter } from 'react-router'
import App from './App'
import ProductsPage from '@/features/products/pages/ProductsPage'
import ProductDetailsPage from '@/features/products/pages/ProductDetailsPage'
import LoginPage from '@/features/auth/pages/LoginPage'
import EmailConfirmedPage from '@/features/auth/pages/EmailConfirmedPage'
import ProfilePage from '@/features/auth/pages/ProfilePage'
import NotFound from '@/shared/ui/NotFound'
import CheckoutPage from '@/features/checkout/pages/CheckoutPage'
import OrderDetailsPage from '@/features/orders/pages/OrderDetailsPage'
import OrdersHistoryPage from '@/features/orders/pages/OrdersHistoryPage'
import FavoritesPage from '@/features/favorites/components/FavoritesPage'

export const router = createBrowserRouter([
    {
        path: '/',
        element: <App />,
        children: [
            { index: true, element: <ProductsPage /> },
            { path: 'products/:id', element: <ProductDetailsPage /> },
            { path: 'login', element: <LoginPage /> },
            { path: 'email-confirmed', element: <EmailConfirmedPage /> },
            { path: 'profile', element: <ProfilePage /> },
            { path: '*', element: <NotFound /> },
            { path: 'checkout', element: <CheckoutPage /> },
            { path: 'orders', element: <OrdersHistoryPage /> },      // ✅ история
            { path: 'orders/:id', element: <OrderDetailsPage /> },   // ✅ детали
            { path: 'favorites', element: <FavoritesPage /> },       // ✅ избранное
        ],
    },
    {
        path: '/admin',
        lazy: async () => ({ Component: (await import('@/features/admin/components/AdminLayout')).default }),
        children: [
            { index: true, lazy: async () => ({ Component: (await import('@/features/admin/pages/AdminDashboardPage')).default }) },
            { path: 'products', lazy: async () => ({ Component: (await import('@/features/admin/pages/AdminProductsPage')).default }) },
            { path: 'products/:id', lazy: async () => ({ Component: (await import('@/features/admin/pages/AdminProductDetailPage')).default }) },
            { path: 'orders', lazy: async () => ({ Component: (await import('@/features/admin/pages/AdminOrdersPage')).default }) },
            { path: 'orders/:id', lazy: async () => ({ Component: (await import('@/features/admin/pages/AdminOrderDetailPage')).default }) },
            { path: 'categories', lazy: async () => ({ Component: (await import('@/features/admin/pages/AdminCategoriesPage')).default }) },
            { path: 'reviews', lazy: async () => ({ Component: (await import('@/features/admin/pages/AdminReviewsPage')).default }) },
            { path: 'users', lazy: async () => ({ Component: (await import('@/features/admin/pages/AdminUsersPage')).default }) },
            { path: 'users/:id', lazy: async () => ({ Component: (await import('@/features/admin/pages/AdminUserDetailPage')).default }) },
        ],
    },
])