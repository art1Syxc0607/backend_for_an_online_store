import { Link, useSearchParams } from 'react-router'

const STATUS_CONTENT = {
    success: {
        title: 'Email подтверждён',
        message: 'Готово! Теперь вы можете войти в аккаунт.',
        color: 'text-green-600',
    },
    'already-confirmed': {
        title: 'Email уже подтверждён',
        message: 'Этот адрес уже был подтверждён ранее. Можно входить.',
        color: 'text-blue-600',
    },
    invalid: {
        title: 'Ссылка недействительна',
        message:
            'Ссылка устарела или уже была использована. Запросите новое письмо в личном кабинете.',
        color: 'text-red-600',
    },
} as const

type Status = keyof typeof STATUS_CONTENT

function isStatus(value: string): value is Status {
    return value in STATUS_CONTENT
}

export default function EmailConfirmedPage() {
    const [searchParams] = useSearchParams()
    const rawStatus = searchParams.get('status') ?? 'invalid'
    const status: Status = isStatus(rawStatus) ? rawStatus : 'invalid'
    const content = STATUS_CONTENT[status]

    return (
        <div className="max-w-md mx-auto mt-20 bg-white rounded-lg shadow p-8 text-center">
            <h1 className={`text-2xl font-bold mb-4 ${content.color}`}>{content.title}</h1>
            <p className="text-gray-600 mb-6">{content.message}</p>
            <Link
                to="/login"
                className="inline-block px-6 py-2 bg-blue-500 text-white rounded-lg hover:bg-blue-600"
            >
                Перейти к входу
            </Link>
        </div>
    )
}
