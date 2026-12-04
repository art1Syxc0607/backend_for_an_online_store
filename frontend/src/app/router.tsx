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
import AdminLayout from '@/features/admin/components/AdminLayout'
import AdminDashboardPage from '@/features/admin/pages/AdminDashboardPage'
import AdminProductsPage from '@/features/admin/pages/AdminProductsPage'
import AdminProductDetailPage from '@/features/admin/pages/AdminProductDetailPage'
import AdminOrdersPage from '@/features/admin/pages/AdminOrdersPage'
import AdminOrderDetailPage from '@/features/admin/pages/AdminOrderDetailPage'
import AdminCategoriesPage from '@/features/admin/pages/AdminCategoriesPage'
import AdminReviewsPage from '@/features/admin/pages/AdminReviewsPage'
import AdminUsersPage from '@/features/admin/pages/AdminUsersPage'
import AdminUserDetailPage from '@/features/admin/pages/AdminUserDetailPage'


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
        element: <AdminLayout />,
        children: [
            { index: true, element: <AdminDashboardPage /> },
            { path: 'products', element: <AdminProductsPage /> },
            { path: 'products/:id', element: <AdminProductDetailPage /> },
            { path: 'orders', element: <AdminOrdersPage /> },
            { path: 'orders/:id', element: <AdminOrderDetailPage /> },
            { path: 'categories', element: <AdminCategoriesPage /> },
            { path: 'reviews', element: <AdminReviewsPage /> },
            { path: 'users', element: <AdminUsersPage /> },
            { path: 'users/:id', element: <AdminUserDetailPage /> },
        ],
    },
])