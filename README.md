# Backend for an Online Store

[![CI](https://github.com/art1Syxc0607/backend_for_an_online_store/actions/workflows/ci.yml/badge.svg)](https://github.com/art1Syxc0607/backend_for_an_online_store/actions/workflows/ci.yml)

Учебный интернет-магазин: backend на **ASP.NET Core 8** (Clean Architecture, CQRS/MediatR) и
frontend на **React 19 + TypeScript + Vite**.

Проект покрывает полный сценарий магазина: регистрация и вход по JWT, каталог и фильтры,
корзина, оформление и оплата заказа, избранное, отзывы с фото/видео, админ-панель и
AI-ассистент по каталогу.

> **Статус:** учебный/демонстрационный проект. Платёжный шлюз и часть интеграций —
> заглушки (см. раздел [Известные ограничения](#известные-ограничения)).

---

## Попробовать магазин локально

1. Скопируйте `.env.example` в `.env`. Задайте свои `DB_PASSWORD`, `ADMIN_PASSWORD` и случайный `JWT__KEY` длиной от 32 байт. Для локального демо установите `Demo__Enabled=true` и оставьте `DOMAIN=localhost`.
2. Запустите `docker compose up -d --build` и откройте [магазин](https://localhost). Для локального HTTPS браузер может попросить подтвердить доверие сертификату Caddy.
3. Войдите как **demo@example.test** с паролем **DemoStore123!**. У покупателя уже подтверждена почта. Добавьте товар в корзину, оформите заказ и нажмите **Демо-оплата**. Заказ получит статус «Оплачен», который виден и в истории. Деньги не списываются.

Для просмотра админки войдите как `admin@store.com` со своим `ADMIN_PASSWORD`. Пароль применяется только при создании администратора. Если база сохранилась с предыдущей версии, смените старый пароль через восстановление доступа. Флаг демо управляет созданием покупателя: отключение флага не удаляет существующий аккаунт и его заказы. Для публичного стенда используйте отдельную базу с выключенным деморежимом.

### Как выглядит покупка

| Каталог | Оформление | Оплаченный заказ |
|---|---|---|
| [![Каталог](docs/screenshots/catalog.png)](docs/screenshots/catalog.png) | [![Оформление](docs/screenshots/checkout.png)](docs/screenshots/checkout.png) | [![Статус заказа](docs/screenshots/order.png)](docs/screenshots/order.png) |

[Панель администратора после демопокупки](docs/screenshots/admin.png) показывает выручку, прибыль и популярные товары за выбранный период.

## Содержание

- [Стек](#стек)
- [Архитектура](#архитектура)
- [Возможности](#возможности)
- [Структура репозитория](#структура-репозитория)
- [Требования](#требования)
- [Быстрый старт (локально)](#быстрый-старт-локально)
- [Конфигурация](#конфигурация)
- [Запуск в Docker](#запуск-в-docker)
- [API](#api)
- [База данных](#база-данных)
- [Фоновые задачи и кэш](#фоновые-задачи-и-кэш)
- [Тесты](#тесты)
- [Известные ограничения](#известные-ограничения)
- [Troubleshooting](#troubleshooting)

---

## Стек

### Backend

| Компонент | Версия / назначение |
|---|---|
| .NET | 8.0 (проекты `Domain`, `Application`, `Infrastructure`, `WebApi`) |
| ASP.NET Core | Web API, JWT Bearer, Swagger |
| EF Core + Npgsql | 8.0.14 / 8.0.0, PostgreSQL |
| MediatR | 14.x — CQRS (команды/запросы) |
| FluentValidation | 12.x — валидация команд и запросов |
| AutoMapper | 16.x — маппинг DTO |
| Serilog | 10.x — консоль + файловые логи |
| BCrypt.Net-Next | хеширование паролей |
| MailKit | отправка email (SMTP) |
| Microsoft.Agents.AI + OpenAI SDK | AI-ассистент через Groq (OpenAI-совместимый API) |
| IPinfo | геолокация по IP |

### Frontend

| Компонент | Версия / назначение |
|---|---|
| React | 19 |
| TypeScript | 6 |
| Vite | 8 |
| React Router | 8 |
| TanStack Query | серверное состояние |
| Axios | HTTP-клиент (`baseURL = /api`) |
| Tailwind CSS | 4 |
| ESLint | 10 |

### Тесты

xUnit, FluentAssertions, Moq, EF InMemory, Testcontainers.PostgreSql + Respawn
(интеграционные тесты).

---

## Архитектура

Магазин работает как монолит с одним процессом API. Для запуска через Compose нужны четыре сервиса.
Образы `api` и `web` собираются из [WebApi/Dockerfile](WebApi/Dockerfile) и [frontend/Dockerfile](frontend/Dockerfile).
PostgreSQL и Caddy используют готовые образы.

```mermaid
flowchart LR
    Browser[Браузер] -->|HTTPS| Caddy[caddy]
    Caddy --> Web[web · nginx и React]
    Web -->|API и медиа| API[api · ASP.NET Core]
    API --> DB[(db · PostgreSQL)]
    API --> Uploads[(Том uploads)]
    API -.-> Groq[Groq]
    API -.-> Mail[SMTP]
```

Направление зависимостей строгое:

```
WebApi  ──►  Infrastructure  ──►  Application  ──►  Domain
   │                                  │
   └──────────────►───────────────────┘
```

| Проект | Ответственность | Зависит от |
|---|---|---|
| `Domain` | Сущности, enum'ы, доменные исключения, бизнес-инварианты | — |
| `Application` | MediatR CQRS (`Commands/`, `Queries/`), DTO, валидаторы, behaviors, интерфейсы репозиториев/сервисов | `Domain` |
| `Infrastructure` | EF Core (`AppDbContext`), миграции, репозитории, `UnitOfWork`, JWT, email, платежи, IP-геолокация, AI-агент, фоновые задачи | `Application`, `Domain` |
| `WebApi` | Контроллеры (`api/*`), middleware, DI-композиция, Swagger, Serilog, seeding | `Application`, `Infrastructure` |

Поток обработки запроса:

```
Controller → IMediator.Send(command/query) → ValidationBehavior → CachingBehavior
           → Handler → Repository / IUnitOfWork → PostgreSQL
```

Контроллеры не работают с `DbContext`/репозиториями напрямую.

В `Application` объявлены интерфейсы сервисов и репозиториев. Реализации подключаются в `Infrastructure`.
Отдельный путь для чата проходит через `AgentController`, `AgentService` и `IAgentResponder`.

---

## Возможности

- **Аутентификация и пользователи**
  - регистрация, вход, JWT Bearer;
  - подтверждение email по токену, повторная отправка письма;
  - сброс пароля по 6-значному коду (BCrypt-хеш, ограничение попыток, одноразовое использование);
  - роли `User` и `Admin`, блокировка/активность пользователя в доменной модели.
- **Каталог**
  - товары, категории, фильтры, сортировка, пагинация;
  - популярные товары, товары с низким остатком (админ);
  - загрузка изображений/видео товара.
- **Корзина и заказы**
  - корзина на пользователя, изменение количества, очистка;
  - checkout с резервированием остатков (пессимистичные блокировки `FOR NO KEY UPDATE`);
  - история заказов, отмена, получение заказа;
  - жизненный цикл заказа: создан → оплачен → отправлен → доставлен → получен.
- **Платежи**
  - демо-оплата в один клик через `POST /api/order/{orderId}/demo-pay`. Повторный запрос не меняет остаток второй раз.
  - отдельный двухэтапный сценарий с созданием платежа или повторным использованием свежего `Pending`-платежа (< 30 минут),
  - подтверждение оплаты с проверкой владельца,
  - частичный уникальный индекс: один `Pending`-платёж на заказ.
- **Избранное** — добавление/удаление (идемпотентно), список, проверка.
- **Отзывы** — один отзыв на пользователя и товар, рейтинг, медиафайлы, ответ администратора.
- **Админ-панель** — CRUD товаров/категорий, заказы, пользователи, отзывы, дашборд
  (заказы за период, выручка, популярные товары).
- **AI-ассистент** — чат по каталогу (гость и авторизованный пользователь), история диалогов,
  инструменты поиска товаров/категорий.
- **Фон** — очередь email, очистка просроченных заказов, кодов сброса пароля и диалогов агента.

---

## Структура репозитория

```
.
├── Domain/                     # сущности и доменные правила
├── Application/                # CQRS, DTO, валидаторы, интерфейсы
│   ├── Behaviors/              # Validation, Caching, CacheInvalidation
│   ├── Commands/
│   ├── Queries/
│   ├── Validators/
│   └── Interfaces/
├── Infrastructure/             # EF Core, репозитории, сервисы, фоновые задачи
│   ├── Data/                   # AppDbContext, SeedData, ProductSeeder
│   ├── Migrations/             # EF-миграции
│   ├── Repositories/
│   ├── Services/
│   ├── Cleanup/
│   └── Options/
├── WebApi/                     # контроллеры, middleware, Program.cs
│   ├── Controllers/
│   ├── Middleware/
│   └── appsettings.json
├── DomainTests/                # unit-тесты домена
├── ApplicationTests/           # unit-тесты Application (EF InMemory / Moq)
├── InfrastructureTests/        # unit-тесты Infrastructure
├── WebAPITests/                # интеграционные тесты (Testcontainers + Respawn)
├── frontend/                   # React + Vite приложение
├── docker-compose.yml          # PostgreSQL + API + nginx + Caddy
├── Caddyfile                   # TLS reverse proxy
├── .env.example                # шаблон секретов
└── Backend_for_an_online_store.sln
```

### Frontend

Исходники организованы по фичам:

```
frontend/src/
├── app/                        # провайдеры, роутинг, layout
├── features/
│   ├── admin/
│   ├── agent-chat/
│   ├── auth/
│   ├── cart/
│   ├── checkout/
│   ├── current-order/
│   ├── favorites/
│   ├── orders/
│   ├── products/
│   └── reviews/
└── shared/                     # api-клиент, ui-компоненты, утилиты
```

Axios-клиент (`shared/api/client.ts`) ходит на `/api`, подставляет JWT из
`localStorage["access_token"]` и при `401` очищает токен.

---

## Требования

- **.NET SDK 8** для приложения и `WebAPITests`, **.NET SDK 9** для трёх проектов модульных тестов.
- **PostgreSQL 16+** (проверено на 18). База по умолчанию: `WebStoreProjectDb`, пользователь
  `postgres`.
- **Node.js 22.22+ или 24 LTS** и npm (для frontend).
- **Docker + Docker Compose** — опционально, для контейнерного запуска и интеграционных тестов.
- `dotnet-ef`:
  ```powershell
  dotnet tool install --global dotnet-ef
  ```

---

## Быстрый старт (локально)

### 1. PostgreSQL

Создайте базу (если её ещё нет):

```powershell
psql -h localhost -U postgres -c "CREATE DATABASE \"WebStoreProjectDb\";"
```

Строка подключения лежит в `WebApi/appsettings.json`:

```
Host=localhost;Port=5432;Database=WebStoreProjectDb;Username=postgres
```

Пароль **не хранится в файле** — `Infrastructure/DependencyInjection.cs` дописывает
`;Password=<DB_PASSWORD>` из переменной окружения.

### 2. Переменные окружения

PowerShell:

```powershell
$env:DB_PASSWORD  = 'ваш-пароль-postgres'
$env:ADMIN_PASSWORD = 'ваш-пароль-администратора'
$env:JWT__KEY     = 'случайная-строка-минимум-32-байта'
```

Обязательные:

- `ADMIN_PASSWORD` — для создания первого администратора на пустой базе,
- `DB_PASSWORD` — пароль PostgreSQL,
- `JWT__KEY` — минимум 32 байта (256 бит), иначе `JwtOptions.Load` бросает исключение.

Опционально (нужны только для соответствующих фич):

```powershell
$env:GROQ_API_KEY   = 'gsk_...'          # AI-ассистент
$env:Smtp__Password = 'app-password'     # отправка писем
$env:IpInfo__ApiKey = '...'              # геолокация по IP
```

> `JWT__KEY` — это переменная окружения ASP.NET Core: двойное подчёркивание превращается
> в конфигурацию `Jwt:Key` и перекрывает `appsettings.json`.

### 3. Миграции

```powershell
dotnet ef database update --project Infrastructure --startup-project WebApi
```

EF-инструменты выполняют `Program.cs` до `builder.Build()`, поэтому `DB_PASSWORD` и
`JWT__KEY` должны быть заданы и для этой команды.

Если приложение уже запущено и блокирует `WebApi.exe`, используйте:

```powershell
dotnet ef database update --no-build --project Infrastructure --startup-project WebApi
```

### 4. Backend

```powershell
dotnet run --project WebApi --launch-profile https
```

- API: `https://localhost:7197`
- Swagger (только Development): `https://localhost:7197/swagger`

Используйте профиль `https` — Vite-прокси настроен именно на `https://localhost:7197`.
Профиль `http` (порт 5277) фронтендом не используется.

При первом запуске приложение создаёт начальные данные.

- администратор `admin@store.com` с паролем из `ADMIN_PASSWORD`;
- категории;
- 1000 демо-товаров и, при включённом деморежиме, покупателя с подтверждённой почтой.

Базовый seed (админ + категории) выполняется в транзакции под
`pg_advisory_xact_lock(727001)`.

### 5. Frontend

```powershell
cd frontend
npm ci
npm run dev
```

Vite отдаёт приложение на `http://localhost:5173` и проксирует `/api` на
`https://localhost:7197` (самоподписанный сертификат разрешён).

Другие команды:

```powershell
npm run build    # tsc -b && vite build
npm run lint
npm run preview
```

---

## Конфигурация

### Переменные окружения

| Переменная | Обязательна | Назначение |
|---|---|---|
| `DB_PASSWORD` | да | Пароль PostgreSQL; дописывается к connection string |
| `ADMIN_PASSWORD` | при создании администратора | Начальный пароль для `admin@store.com` |
| `Demo__Enabled` | нет | При `true` создаёт подтверждённого демопокупателя |
| `JWT__KEY` | да | Ключ подписи JWT, ≥ 32 байт |
| `JWT__ISSUER` | нет | Issuer токена (по умолчанию `MyAuthServer`) |
| `JWT__AUDIENCE` | нет | Audience токена (по умолчанию `MyAuthClient`) |
| `Jwt__LifetimeMinutes` | нет | Срок жизни нового JWT в минутах, по умолчанию 60 |
| `Agent__Enabled` | нет | По умолчанию `true`. При `false` отключаются генерация ответов и очистка гостевых диалогов |
| `GROQ_API_KEY` | для генерации ответов | Ключ Groq. Без него доступна история диалогов |
| `Smtp__Password` | для email | Пароль приложения Gmail |
| `IpInfo__ApiKey` | для геолокации | Ключ ipinfo.io |
| `Database__MigrateOnStartup` | нет | `true` — применять миграции при старте (в Docker включено) |

В `docker-compose.yml` дополнительно поддерживаются `JWT_KEY` (legacy fallback),
`SMTP_PASSWORD`, `IPINFO_API_KEY`, `DOMAIN`, `POSTGRES_DB`, `POSTGRES_USER`.

### Секции `appsettings.json`

| Секция | Что настраивает |
|---|---|
| `App` | `BaseUrl` (используется в письмах) |
| `ConnectionStrings:DefaultConnection` | PostgreSQL без пароля |
| `Jwt` | `Issuer`, `Audience`; ключ — только через `JWT__KEY` |
| `Smtp` | SMTP-сервер, учётные данные, отправитель |
| `IpInfo` | `ApiKey`, `BaseUrl`, `TimeoutSeconds`, `Enabled` |
| `Agent` | хранение диалогов гостя, интервал очистки |
| `BackgroundServices:ExpiredOrders` | таймаут оплаты (30 мин), интервал проверки (15 мин) |
| `Serilog` | уровни логирования и файловые синки |

Логи пишутся в `logs/all/log-*.txt` и `logs/errors/error-*.txt`.

---

## Запуск в Docker

```powershell
Copy-Item .env.example .env
# заполните DB_PASSWORD, JWT__KEY и ADMIN_PASSWORD
docker compose up -d --build
docker compose ps            # api/web/db должны стать healthy
```

Compose-проект называется `online-store` (задано через `name:`), поэтому имена
volume'ов стабильны и не зависят от пути к репозиторию.

Состав:

| Сервис | Описание |
|---|---|
| `db` | PostgreSQL 16-alpine, volume `pgdata`, healthcheck `pg_isready` |
| `api` | ASP.NET Core, non-root (`app`), `Database:MigrateOnStartup=true`, healthcheck `/health`, volumes `uploads` (wwwroot) и `logs` |
| `web` | frontend, собранный Vite и раздаваемый nginx, healthcheck |
| `caddy` | TLS-прокси на 80/443, автоматический сертификат Let's Encrypt, security-заголовки |

Порядок запуска: `db` (healthy) → `api` (healthy) → `web` (healthy) → `caddy`.
У всех сервисов ограничен размер docker-логов (`10 MB × 3`), у `api` —
`stop_grace_period: 30s`, чтобы фоновые задачи успели завершиться.

Домен задаётся в `.env` (`DOMAIN`). Для локального теста `DOMAIN=localhost` — Caddy
сгенерирует самоподписанный сертификат.

> Если volume `uploads`/`logs` уже создавался старой версией compose (от root),
> после перехода на non-root пользователя может потребоваться однократный
> `docker compose exec -u root api chown -R 1654 /app/wwwroot /app/logs`
> (либо удалить volume и дать ему пересоздаться).

Полезные команды:

```powershell
docker compose logs -f api
docker compose exec db psql -U postgres -d WebStoreProjectDb
docker compose down          # остановить
docker compose down -v       # остановить и удалить данные (volume'ы)
```

---

## API

Базовый префикс — `/api`. Аутентификация — `Authorization: Bearer <JWT>`.
Роли: `User`, `Admin`.

### Публичные / каталог

| Метод | Путь | Описание |
|---|---|---|
| `GET` | `/api/products` | Список товаров (пагинация) |
| `GET` | `/api/products/filter` | Фильтры: категория, цена, поиск, сортировка |
| `GET` | `/api/products/{productId}` | Товар по id |
| `GET` | `/api/products/popularProducts` | Популярные товары |
| `GET` | `/api/categories` | Все категории |
| `GET` | `/api/categories/{id}` | Категория по id |
| `GET` | `/api/review/{productId}` | Отзывы товара |

### Аутентификация — `/api/auth`

| Метод | Путь | Доступ | Описание |
|---|---|---|---|
| `POST` | `/register` | аноним | Регистрация, возвращает JWT |
| `POST` | `/login` | аноним | Вход |
| `POST` | `/change-password` | аноним | Запрос кода сброса пароля на email |
| `POST` | `/reset-password` | аноним | Сброс пароля по коду |
| `GET` | `/profile` | `[Authorize]` | Профиль текущего пользователя |
| `GET` | `/confirm-email` | аноним | Подтверждение email по `userId` + `token`; редирект на `{App:FrontendUrl}/email-confirmed?status=...` |
| `GET` | `/resend-confirmation-email` | `[Authorize]` | Повторная отправка письма |

### Корзина — `/api/cart` (`[Authorize]`)

| Метод | Путь | Описание |
|---|---|---|
| `GET` | `/` | Корзина пользователя |
| `POST` | `/` | Добавить товар |
| `PUT` | `/items` | Изменить количество |
| `DELETE` | `/items/{productId}` | Удалить позицию |
| `DELETE` | `/clear` | Очистить корзину |
| `POST` | `/Checkout` | Оформить заказ из корзины |

### Заказы — `/api/order` (`[Authorize]`)

| Метод | Путь | Описание |
|---|---|---|
| `GET` | `/history` | История заказов (пагинация, период) |
| `GET` | `/{orderId}` | Заказ по id (с проверкой владельца) |
| `POST` | `/` | Создать заказ |
| `POST` | `/initiate` | Инициировать оплату |
| `POST` | `/confirm` | Подтвердить оплату |
| `POST` | `/{orderId}/demo-pay` | Оплатить заказ в деморежиме одним запросом |
| `POST` | `/receive/{orderId}` | Подтвердить получение |
| `PUT` | `/Cancel` | Отменить заказ |

### Избранное — `/api/favorites` (`[Authorize]`)

| Метод | Путь | Описание |
|---|---|---|
| `GET` | `/` | Список избранного |
| `POST` | `/{productId}` | Добавить |
| `DELETE` | `/{productId}` | Удалить (идемпотентно) |
| `GET` | `/{productId}/check` | Проверить наличие |

### Отзывы — `/api/review`

| Метод | Путь | Описание |
|---|---|---|
| `GET` | `/` | Отзывы текущего пользователя |
| `GET` | `/{productId}` | Отзывы товара (публично) |
| `POST` | `/` | Оставить отзыв |
| `PUT` | `/` | Редактировать отзыв |
| `DELETE` | `/{reviewId:int}` | Удалить отзыв |
| `POST` | `/{reviewId}/files` | Загрузить фото/видео |
| `DELETE` | `/{reviewId}/files` | Удалить файлы |

### AI-агент — `/api/agent` (анонимно)

| Метод | Путь | Описание |
|---|---|---|
| `GET` | `/status` | Настроена ли генерация ответов, без обращения к Groq |
| `POST` | `/chat` | Сообщение ассистенту (гость или пользователь) |
| `GET` | `/conversations` | Список диалогов |
| `GET` | `/conversations/{sessionId}` | Диалог с сообщениями |
| `PUT` | `/conversations/{sessionId}/title` | Переименовать диалог |
| `DELETE` | `/conversations/{conversationId}` | Удалить диалог |

Для гостя API создаёт cookie `guest_id`. После семи дней без активности гостевой диалог может быть удалён.
Сообщения хранятся отдельно для отображения в интерфейсе. В `JsonState` сохраняется состояние сессии агентного фреймворка.
Отправка, переименование и удаление одного диалога используют общий семафор на `sessionId`.
Разные диалоги могут обрабатываться одновременно. Семафор действует в пределах процесса.
При отключённом агенте или сбое провайдера отправка возвращает `503`. Отдельная политика для чата по умолчанию допускает 10 запросов в минуту на пользователя или IP гостя, затем возвращает `429`.

### Админка (`[Authorize(Roles = "Admin")]`)

| Префикс | Возможности |
|---|---|
| `/api/admin/product` | CRUD товаров, файлы, `GET filtered`, `GET low-stock/{limit}` |
| `/api/admin/category` | CRUD категорий |
| `/api/admin/order` | Список/детали заказов, `ship/{id}`, `deliver/{id}` |
| `/api/admin/users` | Список/детали, `promote`, `demote` |
| `/api/admin/reviews` | Модерация, ответ администратора |
| `/api/admin/dashboard` | Заказы за период, выручка, популярные товары |

---

## База данных

При обновлении старой базы сначала сделайте резервную копию. Миграция
`CartConcurrencyAndRequiredRelations` объединяет повторяющиеся строки корзины по товару и суммирует количество.
Откат миграции снимает уникальный индекс, но не восстанавливает исходное разбиение на строки.

### Миграции

- Миграции лежат в `Infrastructure/Migrations`, применяются **вручную**
  (локально) или автоматически при `Database:MigrateOnStartup=true` (Docker).
- Всегда указывайте `--project Infrastructure --startup-project WebApi` — design-time
  фабрики нет, а `Microsoft.EntityFrameworkCore.Design` подключён только в `WebApi`.

```powershell
# применить
dotnet ef database update --project Infrastructure --startup-project WebApi

# добавить новую
dotnet ef migrations add <Name> --project Infrastructure --startup-project WebApi

# проверить, что модель и snapshot совпадают
dotnet ef migrations has-pending-model-changes --project Infrastructure --startup-project WebApi
```

### Основные таблицы

`Users`, `Categories`, `Products`, `Carts`, `CartItems`, `Orders`, `OrderItems`,
`Payments`, `Favorites`, `Reviews`, `PasswordResetCodes`, `AgentConversations`,
`AgentMessages`.

### Конкурентность и инварианты

- **Optimistic concurrency** через системную колонку PostgreSQL `xmin` (EF Core
  concurrency token) — для `Product`, `Order`, `Payment`, `Review`, `Category`, `User`,
  `Cart`, `PasswordResetCode`, `AgentConversation`.
- При изменении позиции меняется и `Cart.UpdatedAt`. EF проверяет исходный `xmin` корзины при сохранении.
  При конфликте транзакция откатывается, клиент получает `409` и перечитывает корзину без автоматического повтора команды.
  Это защищает от потери параллельной записи. Два последовательно обработанных добавления считаются отдельными действиями.
- Оформление заказа блокирует корзину, затем отдельным запросом читает позиции с `FOR UPDATE NOWAIT`.
  Если позицию уже меняют, запрос возвращает `409`. Товары блокируются в порядке возрастания ID.
  Резерв меняют только операции с заказами. Администратор видит резерв и не может уменьшить складской остаток ниже него.
- Изменения ролей выполняются под общей транзакционной блокировкой с повторной проверкой прав.
  Выдача и использование кода сброса пароля синхронизируются по пользователю. Действует только последний код.
- **Pessimistic locks** (`SELECT ... FOR NO KEY UPDATE` / `FOR UPDATE`) — только там, где
  это требуется инвариантом: checkout/резервирование остатков, инициация и подтверждение
  платежа, сброс пароля, удаление товара.
- **Уникальные индексы:**
  - `Users.Email`, `Users.UserName`;
  - `Categories.NormalizedName` — вычисляемая колонка `lower(btrim("Name"))`;
  - `Products.NormalizedSku` — вычисляемая колонка `lower(btrim("Sku"))`;
  - `CartItems (CartId, ProductId)` — одна позиция товара в корзине. Миграция объединяет старые дубликаты, суммируя количество,
  - `Favorites (UserId, ProductId)`,
  - `Reviews (UserId, ProductId)` — один отзыв на товар;
  - `Payments (OrderId) WHERE Status = 0` — один `Pending`-платёж на заказ.
- **Базовый seed** (`SeedData`: админ, категории) защищён advisory-блокировкой
  `pg_advisory_xact_lock(727001)` и выполняется в транзакции, чтобы несколько инстансов не
  создавали дубликаты. `ProductSeeder` этой блокировкой не покрыт.
- PostgreSQL-ошибки маппятся в HTTP в `ExceptionHandlingMiddleware`:
  `23505 → 409 DUPLICATE_ENTRY`, `23503 → 409 REFERENCE_CONFLICT`,
  `40001/40P01/55P03 → 409 CONCURRENCY_RETRY`, `DbUpdateConcurrencyException → 409`.

---

## Фоновые задачи и кэш

| Компонент | Назначение |
|---|---|
| `EmailBackgroundTaskQueue` + `EmailBackgroundService` | Очередь email (bounded, 100), один reader |
| `CleanupBackgroundService` | Планировщик периодических задач |
| `ExpiredOrdersCleanupTask` | Отмена неоплаченных заказов и возврат остатков |
| `PasswordResetCodesCleanupTask` | Удаление просроченных кодов сброса |
| `ExpiredAgentConversationsCleanupTask` | Удаление старых диалогов гостя |
| `IMemoryCache` + `CachingBehavior` | Запрос фиксирует версию группы товаров, категорий или отзывов перед чтением БД. После успешной команды `CacheInvalidationBehavior` обновляет затронутые версии. Старые записи истекают по TTL. Версии действуют внутри одного процесса API. |

---

## Тесты

```powershell
# все тесты
dotnet test Backend_for_an_online_store.sln

# только unit-проекты
dotnet test DomainTests
dotnet test ApplicationTests
dotnet test InfrastructureTests

# один класс
dotnet test WebAPITests --filter "FullyQualifiedName~AuthFlowTests"
```

### Что проверяется

- `DomainTests`, `ApplicationTests` и `InfrastructureTests` используют .NET 9, Moq и EF InMemory.
  Для проверки семафоров агент заменяется управляемой имитацией ответа.
- `WebAPITests` использует .NET 8, Docker, Testcontainers и Respawn. Тесты поднимают PostgreSQL 16,
  применяют миграции и создают собственные учётные записи. Рабочая база и ключ Groq не нужны.
- [Проверки конкурентности](WebAPITests/Concurrency/ConcurrencyTests.cs) охватывают параллельные покупки,
  повторные платежи, правки корзины, одновременное изменение ролей и запросы сброса пароля.
- [GitHub Actions](.github/workflows/ci.yml) при push и pull request запускает отдельные задания для модульных тестов,
  интеграционных тестов и frontend (`npm ci`, ESLint, TypeScript, Vite).

### Нагрузочные тесты

В [инструкции по k6](loadtest/README.md) описаны стенд, подготовка пользователей, профили нагрузки и отчёты.
Сценарии покрывают каталог, авторизацию, покупку с двухэтапной оплатой и смешанный трафик.
Используйте отдельную тестовую базу. Скрипт сброса удаляет заказы и содержимое корзин.

---

## Известные ограничения

- Оплата имитируется. Магазин не принимает платёжные реквизиты и не проводит реальные списания.
- Приложение рассчитано на один экземпляр API. Кэш, лимиты запросов и очередь писем находятся в памяти процесса.
  Запрос, начатый до инвалидации, может вернуть прежнее значение. Новые чтения используют новую версию группы.
- Срок действия JWT в `ExpiresIn` совпадает с `exp`. Нет refresh-токенов и общего механизма отзыва ранее выданных JWT.
  После смены пароля или роли старые токены могут оставаться действительными до истечения срока.
- Для загрузок проверяются размер, расширение, MIME-тип и сигнатура. SVG запрещён.
  Проверка заголовка файла не заменяет полную проверку содержимого. Загруженные файлы хранятся в `wwwroot` или в томе `uploads`.
- Для публичного развёртывания нужно ограничить доверенные прокси и разрешённые хосты, настроить SMTP,
  обновить версию .NET и убрать демонстрационные учётные записи. Для ссылок подтверждения почты доступен `App:PublicApiUrl`.
- Каталог использует сгенерированные товары и локальную заглушку для отсутствующих фотографий.
  При удалении товара его позиции в корзинах удаляются каскадно. Внешние ключи запрещают удалять товары и пользователей с историей заказов.

---

## Troubleshooting

| Симптом | Причина / решение |
|---|---|
| `28P01: password authentication failed` | Неверный `DB_PASSWORD`. Проверьте `$env:DB_PASSWORD` и пользователя PostgreSQL |
| `JWT signing key is not configured` | Не задан `JWT__KEY` (≥ 32 байт) |
| `Password not found. Set DB_PASSWORD...` | Не задан `DB_PASSWORD` |
| `dotnet ef` падает на `Program.cs` | EF выполняет startup-проект; задайте `DB_PASSWORD` и `JWT__KEY` перед командой |
| `The process cannot access the file 'WebApi.exe'` | Запущено приложение. Остановите его или используйте `dotnet ef ... --no-build` |
| Frontend не видит API | Запускайте backend в профиле `https` (7197), а не `http` (5277) |
| `database "WebStoreProjectDb" does not exist` | Создайте БД и примените миграции |
| Агент отвечает ошибкой | Не задан `GROQ_API_KEY` |
| Письма не отправляются | Пустой `Smtp:Password` / `Smtp__Password` |
| Тесты `WebAPITests` падают | Не запущен Docker / нет прав на Testcontainers |

---

## Лицензия

Учебный проект; отдельная лицензия не указана.
