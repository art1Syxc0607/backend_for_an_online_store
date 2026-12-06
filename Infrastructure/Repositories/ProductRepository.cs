using Application.Commands.Product;
using Application.Common;
using Application.DTOs.Admin.Product;
using Application.DTOs.Product;
using Application.Interfaces;
using Application.Queries.Admin.Dashboard;
using Application.Queries.Admin.Product;
using Application.Queries.Product;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Infrastructure.Repositories;

public class ProductRepository : IProductRepository
{
    private readonly AppDbContext _dpContext;
    public ProductRepository(AppDbContext dpContext) => _dpContext = dpContext;

    public async Task<Product?> GetByIdAsync(int id, CancellationToken ct = default )
    {
        return await _dpContext.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task<List<Product>?> GetByIdsAsync(List<int> Ids, CancellationToken ct = default)
    {
        var result = await _dpContext.Products
            .Where(p => Ids.Contains(p.Id))
            .ToListAsync(ct);
        return result;
    }

    public async Task<List<Product>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<int> ids,
        CancellationToken ct = default)
    {
        var orderedIds = ids
            .Where(id => id > 0)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        if (orderedIds.Length == 0)
            return new List<Product>();

        // FOR NO KEY UPDATE is enough because we never change the primary key.
        // ORDER BY makes the lock acquisition order deterministic and prevents
        // deadlocks between checkouts that contain the same products.
        var products = await _dpContext.Products
            .FromSqlInterpolated(
                $@"SELECT *, xmin FROM ""Products""
                   WHERE ""Id"" = ANY({orderedIds})
                   ORDER BY ""Id""
                   FOR NO KEY UPDATE")
            .ToListAsync(ct);

        // A tracked entity is not refreshed by a tracking query. Reload it while
        // the row lock is still held so business checks use the current values.
        foreach (var product in products)
            await _dpContext.Entry(product).ReloadAsync(ct);

        return products;
    }

    public async Task<Product?> GetProductForUpdateAsync(
        int id,
        CancellationToken ct = default)
    {
        var product = await _dpContext.Products
            .FromSqlInterpolated(
                $@"SELECT *, xmin FROM ""Products""
                   WHERE ""Id"" = {id}
                   FOR NO KEY UPDATE")
            .FirstOrDefaultAsync(ct);

        if (product == null)
            return null;

        // Reload while the row lock is still held so business checks use
        // the current values and EF tracks the latest xmin for optimistic
        // concurrency protection.
        await _dpContext.Entry(product).ReloadAsync(ct);

        return product;
    }

    private static readonly Expression<Func<Product, ProductResponseDto>> CatalogProduct = product =>
        new ProductResponseDto
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            ReservedQuantity = product.ReservedQuantity,
            AverageRating = product.Reviews.Where(review => review.Status == ReviewStatus.Approved)
                .Average(review => (double?)review.Rating) ?? 0,
            CountOfReviews = product.Reviews.Count(review => review.Status == ReviewStatus.Approved),
            AmountOfRecieved = product.AmountOfReceived,
            AmountOfPaid = product.AmountOfPaid,
            AmountOfCanceled = product.AmountOfCanceled,
            CountOfOrdersContainThisProduct = product.OrderItems.Count,
            ImageUrls = product._imageUrls,
            VideoUrls = product._videoUrls,
            CreatedAt = product.CreatedAt,
            UpdatedAt = product.UpdatedAt,
            CategoryId = product.CategoryId,
            CategoryName = product.Category == null ? null : product.Category.Name
        };

    private static readonly Expression<Func<Product, AdminProductDto>> AdminProduct = product =>
        new AdminProductDto
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            PurchasePrice = product.PurchasePrice,
            StockQuantity = product.StockQuantity,
            ReservedQuantity = product.ReservedQuantity,
            AvailableQuantity = product.StockQuantity - product.ReservedQuantity,
            AverageRating = product.Reviews.Average(review => (double?)review.Rating) ?? 0,
            CountOfReviews = product.Reviews.Count,
            AmountOfRecieved = product.AmountOfReceived,
            AmountOfPaid = product.AmountOfPaid,
            AmountOfCanceled = product.AmountOfCanceled,
            CountOfOrdersContainThisProduct = product.OrderItems.Count,
            ImageUrls = product._imageUrls,
            VideoUrls = product._videoUrls,
            CreatedAt = product.CreatedAt,
            UpdatedAt = product.UpdatedAt,
            CategoryId = product.CategoryId,
            CategoryName = product.Category == null ? null : product.Category.Name
        };

    public Task<ProductResponseDto?> GetCatalogProductAsync(int id, CancellationToken ct = default)
        => _dpContext.Products.AsNoTracking().Where(product => product.Id == id)
            .Select(CatalogProduct).SingleOrDefaultAsync(ct);

    public Task<AdminProductDto?> GetAdminProductAsync(int id, CancellationToken ct = default)
        => _dpContext.Products.AsNoTracking().Where(product => product.Id == id)
            .Select(AdminProduct).SingleOrDefaultAsync(ct);

    public Task<PagedResult<ProductResponseDto>> GetAllProductsAsync(
        int pageNumber, int pageSize, CancellationToken ct = default)
        => GetProductPageAsync(_dpContext.Products.AsNoTracking().OrderByDescending(product => product.CreatedAt),
            CatalogProduct, pageNumber, pageSize, ct);

    public Task<PagedResult<ProductResponseDto>> GetProductsFilter(
        GetProductsFilterCommand command, CancellationToken ct = default)
        => GetProductPageAsync(
            FilterProducts(command.SearchText, command.CategoryId, command.PriceLimitMin, command.PriceLimitMax,
                command.OnlyAvailable).ApplySorting(command.SortBy, command.SortDesc, approvedReviewsOnly: true),
            CatalogProduct, command.PageNumber ?? 1, command.PageSize ?? 20, ct);

    public Task<PagedResult<AdminProductDto>> GetAdminProductsAsync(
        GetAdminProductsQuery query, CancellationToken ct = default)
        => GetProductPageAsync(
            FilterProducts(query.SearchText, query.CategoryId, query.PriceLimitMin, query.PriceLimitMax,
                query.OnlyAvailable).ApplySorting(query.SortBy, query.SortDesc),
            AdminProduct, query.PageNumber ?? 1, query.PageSize ?? 20, ct);

    public Task<List<ProductSearchResultDto>> SearchProductsAsync(
        string searchText, int maxResults, CancellationToken ct = default)
        => FilterProducts(searchText)
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .Take(maxResults)
            .Select(product => new ProductSearchResultDto(
                product.Name, product.Price, product.StockQuantity - product.ReservedQuantity))
            .ToListAsync(ct);

    private IQueryable<Product> FilterProducts(
        string? searchText, int? categoryId = null, decimal? minPrice = null, decimal? maxPrice = null,
        bool? onlyAvailable = null)
    {
        var search = searchText?.ToLowerInvariant();
        return _dpContext.Products.AsNoTracking()
            .WhereIf(categoryId.HasValue, product => product.CategoryId == categoryId)
            .WhereIf(!string.IsNullOrWhiteSpace(search), product =>
                product.Name.ToLower().Contains(search!) ||
                (product.Description != null && product.Description.ToLower().Contains(search!)))
            .WhereIf(minPrice.HasValue, product => product.Price >= minPrice)
            .WhereIf(maxPrice.HasValue, product => product.Price <= maxPrice)
            .WhereIf(onlyAvailable == true, product => product.StockQuantity > product.ReservedQuantity);
    }

    private static async Task<PagedResult<T>> GetProductPageAsync<T>(
        IOrderedQueryable<Product> query, Expression<Func<Product, T>> projection,
        int pageNumber, int pageSize, CancellationToken ct)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var totalCount = await query.CountAsync(ct);
        var offset = (pageNumber - 1L) * pageSize;
        if (offset >= totalCount)
            return PagedResult<T>.Create([], totalCount, pageNumber, pageSize);

        var items = await query.ThenBy(product => product.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(projection)
            .ToListAsync(ct);
        return PagedResult<T>.Create(items, totalCount, pageNumber, pageSize);
    }

    public async Task<int> AddProductAsync(Product product, CancellationToken ct = default)
    {
        await _dpContext.Products.AddAsync(product, ct);
        return product.Id;
    }

    public Task DeleteProductAsync(Product product, CancellationToken ct = default)
    {
        _dpContext.Products.Remove(product);
        return Task.CompletedTask;
    }

    public Task<bool> ProductExist(int id, CancellationToken ct = default)
        => _dpContext.Products.AnyAsync(product => product.Id == id, ct);

    public async Task<(List<PopularProductDto> Items, int TotalCount)>
        GetMostPopularProductsForThePeriodAsync(
            GetMostPopularProductsForThePeriodCommand command,
            CancellationToken ct = default)
    {
        // Подставляем параметры страницы по умолчанию.
        var pageNumber = command.PageNumber ?? 1;
        var pageSize = command.PageSize ?? 20;

        // Используем один фильтр для подсчёта и выборки страницы.
        var orderItems = GetOrderItemsInUtcDays(command.FirstDayOfThePeriod, command.LastDayOfThePeriod);

        // Считаем уникальные товары по всему периоду. Это число нужно для расчёта страниц.
        var totalCount = await orderItems.Select(item => item.ProductId).Distinct().CountAsync(ct);

        // Группируем позиции по товару. Order хранит одну позицию на товар,
        // поэтому число позиций в группе равно числу заказов с этим товаром.
        var stats = await orderItems
            .GroupBy(item => item.ProductId)
            .Select(group => new
            {
                ProductId = group.Key,
                OrderedQuantity = group.Sum(item => item.Quantity),
                OrderCount = group.Count(),
                // Берём текущие статусы заказов, чьи позиции попали в период.
                Pending = group.Count(item => item.Order.Status == OrderStatus.Pending),
                Paid = group.Count(item => item.Order.Status == OrderStatus.Paid),
                Shipped = group.Count(item => item.Order.Status == OrderStatus.Shipped),
                Delivered = group.Count(item => item.Order.Status == OrderStatus.Delivered),
                Received = group.Count(item => item.Order.Status == OrderStatus.Received),
                Cancelled = group.Count(item => item.Order.Status == OrderStatus.Cancelled)
            })
            // Сначала идут товары с большим числом заказов. При равенстве ID
            // задаёт стабильный порядок перед разбивкой на страницы.
            .OrderByDescending(stat => stat.OrderCount)
            .ThenBy(stat => stat.ProductId)
            .Pagination(pageNumber, pageSize)
            .ToListAsync(ct);

        // Если страница пуста, возвращаем общий счётчик без запроса к таблице товаров.
        if (stats.Count == 0)
            return ([], totalCount);

        // Одним запросом загружаем карточки и считаем рейтинг по всем отзывам
        // каждого товара на странице. Словарь связывает результат с агрегатами по ID.
        var productIds = stats.Select(stat => stat.ProductId).ToList();
        var products = await _dpContext.Products
            .AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .Select(product => new
            {
                Product = product,
                AverageRating = product.Reviews.Average(review => (double?)review.Rating) ?? 0,
                ReviewCount = product.Reviews.Count
            })
            .ToDictionaryAsync(item => item.Product.Id, ct);

        // Собираем DTO в порядке ранжирования из запроса статистики.
        var items = stats.Select(stat =>
        {
            var details = products[stat.ProductId];
            var product = details.Product;
            return new PopularProductDto
            {
                ProductId = stat.ProductId,
                Name = product.Name,
                Description = product.Description,
                Price = product.Price,
                StockQuantity = product.StockQuantity,
                ReservedQuantity = product.ReservedQuantity,
                ImageUrls = product.ImageUrls.ToList(),
                VideoUrls = product.VideoUrls.ToList(),
                CategoryId = product.CategoryId,
                CreatedAt = product.CreatedAt,
                UpdatedAt = product.UpdatedAt,

                // Статистика за выбранные даты. TotalPurchases содержит число заказанных единиц.
                AmountOfPendingForThePeriod = stat.Pending,
                AmountOfPaidForThePeriod = stat.Paid,
                AmountOfShippedForThePeriod = stat.Shipped,
                AmountOfDeliveredForThePeriod = stat.Delivered,
                AmountOfReceivedForThePeriod = stat.Received,
                AmountOfCancelledForThePeriod = stat.Cancelled,
                TotalPurchases = stat.OrderedQuantity,
                PresenceInOrders = stat.OrderCount,
                AverageRating = Math.Round(details.AverageRating, 2),
                ReviewCount = details.ReviewCount
            };
        }).ToList();

        return (items, totalCount);
    }

    public async Task<PagedResult<PopularProductDto>> GetMostPopularProductsForThePeriodForUserAsync(
    GetMostPopularProductsForThePeriodForUserCommand command,
    CancellationToken ct = default)
    {
        var pageNumber = Math.Max(1, command.PageNumber ?? 1);
        var pageSize = Math.Clamp(command.PageSize ?? 20, 1, 50);
        var totalCatalogCount = await _dpContext.Products.CountAsync(ct);
        var offset = (pageNumber - 1L) * pageSize;
        if (offset >= totalCatalogCount)
            return PagedResult<PopularProductDto>.Create([], totalCatalogCount, pageNumber, pageSize);

        // ═══════════════════════════════════════════
        // 1. ✅ Товары с PresenceInOrders за период
        // ═══════════════════════════════════════════
        var popularStats = await GetOrderItemsInUtcDays(command.FirstDayOfThePeriod, command.LastDayOfThePeriod)
            .GroupBy(oi => oi.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                TotalPurchases = g.Sum(oi => oi.Quantity),
                PresenceInOrders = g.Count(),
                AmountOfPendingForThePeriod = g.Count(oi =>
                    oi.Order.Status == OrderStatus.Pending),
                AmountOfPaidForThePeriod = g.Count(oi =>
                    oi.Order.Status == OrderStatus.Paid),
                AmountOfShippedForThePeriod = g.Count(oi =>
                    oi.Order.Status == OrderStatus.Shipped),
                AmountOfDeliveredForThePeriod = g.Count(oi =>
                    oi.Order.Status == OrderStatus.Delivered),
                AmountOfReceivedForThePeriod = g.Count(oi =>
                    oi.Order.Status == OrderStatus.Received),
                AmountOfCancelledForThePeriod = g.Count(oi =>
                    oi.Order.Status == OrderStatus.Cancelled)
            })
            .OrderByDescending(x => x.PresenceInOrders)
            .ThenByDescending(x => x.TotalPurchases)
            .ThenBy(x => x.ProductId)
            .ToListAsync(ct);

        var popularIds = popularStats.Select(s => s.ProductId).ToList();
        var popularCount = popularStats.Count;

        // ═══════════════════════════════════════════
        // 3. ✅ Определяем, ЧТО попадает на страницу
        // ═══════════════════════════════════════════
        var skip = (int)offset;
        var take = pageSize;

        // ✅ Сколько товаров взять из популярных
        var popularSkip = Math.Min(skip, popularCount);
        var popularTake = Math.Min(take, popularCount - popularSkip);
        popularTake = Math.Max(0, popularTake);

        // ✅ Сколько товаров взять из каталога (без популярных)
        var catalogSkip = Math.Max(0, skip - popularCount);
        var catalogTake = take - popularTake;

        // ═══════════════════════════════════════════
        // 4. ✅ Берём популярные товары
        // ═══════════════════════════════════════════
        var pagedStats = popularStats
            .Skip(popularSkip)
            .Take(popularTake)
            .ToList();

        var pagedStatsIds = pagedStats.Select(s => s.ProductId).ToList();

        // ═══════════════════════════════════════════
        // 5. ✅ Берём товары каталога (без популярных)
        // ═══════════════════════════════════════════
        var catalogProducts = new List<Product>();

        if (catalogTake > 0)
        {
            catalogProducts = await _dpContext.Products
                .AsNoTracking()
                .Where(p => !popularIds.Contains(p.Id))  // ← исключаем популярные
                .OrderByDescending(p => p.AmountOfPaid)   // ← по общим покупкам
                .ThenByDescending(p => p.AmountOfReceived)
                .ThenByDescending(p => p.CreatedAt)
                .ThenBy(p => p.Id)
                .Skip(catalogSkip)
                .Take(catalogTake)
                .ToListAsync(ct);
        }

        // ═══════════════════════════════════════════
        // 6. ✅ Загружаем популярные товары (для маппинга)
        // ═══════════════════════════════════════════
        var popularProducts = await _dpContext.Products
            .AsNoTracking()
            .Where(p => pagedStatsIds.Contains(p.Id))
            .ToListAsync(ct);

        var popularDict = popularProducts.ToDictionary(p => p.Id);

        // ═══════════════════════════════════════════
        // 7. Статистика по отзывам, видимым в карточке товара.
        // ═══════════════════════════════════════════
        var allProductIds = pagedStatsIds
            .Concat(catalogProducts.Select(p => p.Id))
            .ToList();

        var reviewStats = await _dpContext.Reviews
            .AsNoTracking()
            .Where(r => allProductIds.Contains(r.ProductId) && r.Status == ReviewStatus.Approved)
            .GroupBy(r => r.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                AverageRating = g.Average(r => (double)r.Rating),
                ReviewCount = g.Count()
            })
            .ToDictionaryAsync(x => x.ProductId, ct);

        double GetRating(int productId) =>
            reviewStats.TryGetValue(productId, out var s)
                ? Math.Round(s.AverageRating, 2)
                : 0;

        int GetCount(int productId) =>
            reviewStats.TryGetValue(productId, out var s)
                ? s.ReviewCount
                : 0;

        // ═══════════════════════════════════════════
        // 8. ✅ Маппинг популярных
        // ═══════════════════════════════════════════
        var popularDtos = pagedStats
            .Where(stat => popularDict.ContainsKey(stat.ProductId))
            .Select(stat =>
            {
                var product = popularDict[stat.ProductId];

                return new PopularProductDto
                {
                    ProductId = stat.ProductId,
                    Name = product.Name,
                    Description = product.Description,
                    Price = product.Price,
                    StockQuantity = product.StockQuantity,
                    ReservedQuantity = product.ReservedQuantity,
                    ImageUrls = product.ImageUrls.ToList(),
                    VideoUrls = product.VideoUrls.ToList(),
                    CategoryId = product.CategoryId,
                    CreatedAt = product.CreatedAt,
                    UpdatedAt = product.UpdatedAt,

                    // ✅ Статистика за период
                    TotalPurchases = stat.TotalPurchases,
                    PresenceInOrders = stat.PresenceInOrders,
                    AmountOfPendingForThePeriod = stat.AmountOfPendingForThePeriod,
                    AmountOfPaidForThePeriod = stat.AmountOfPaidForThePeriod,
                    AmountOfShippedForThePeriod = stat.AmountOfShippedForThePeriod,
                    AmountOfDeliveredForThePeriod = stat.AmountOfDeliveredForThePeriod,
                    AmountOfReceivedForThePeriod = stat.AmountOfReceivedForThePeriod,
                    AmountOfCancelledForThePeriod = stat.AmountOfCancelledForThePeriod,

                    // ✅ Рейтинг
                    AverageRating = GetRating(product.Id),
                    ReviewCount = GetCount(product.Id),

                    // ✅ Общая статистика
                    AmountOfPaid = product.AmountOfPaid,
                    AmountOfReceived = product.AmountOfReceived,
                    AmountOfCanceled = product.AmountOfCanceled
                };
            })
            .ToList();

        // ═══════════════════════════════════════════
        // 9. ✅ Маппинг каталога (без продаж за период)
        // ═══════════════════════════════════════════
        var catalogDtos = catalogProducts.Select(p => new PopularProductDto
        {
            ProductId = p.Id,
            Name = p.Name,
            Description = p.Description,
            Price = p.Price,
            StockQuantity = p.StockQuantity,
            ReservedQuantity = p.ReservedQuantity,
            ImageUrls = p.ImageUrls.ToList(),
            VideoUrls = p.VideoUrls.ToList(),
            CategoryId = p.CategoryId,
            CreatedAt = p.CreatedAt,
            UpdatedAt = p.UpdatedAt,

            // ✅ За период — 0 (не продавался)
            TotalPurchases = 0,
            PresenceInOrders = 0,
            AmountOfPendingForThePeriod = 0,
            AmountOfPaidForThePeriod = 0,
            AmountOfShippedForThePeriod = 0,
            AmountOfDeliveredForThePeriod = 0,
            AmountOfReceivedForThePeriod = 0,
            AmountOfCancelledForThePeriod = 0,

            // ✅ Рейтинг
            AverageRating = GetRating(p.Id),
            ReviewCount = GetCount(p.Id),

            // ✅ Общая статистика
            AmountOfPaid = p.AmountOfPaid,
            AmountOfReceived = p.AmountOfReceived,
            AmountOfCanceled = p.AmountOfCanceled
        }).ToList();

        // ═══════════════════════════════════════════
        // 10. ✅ Объединяем: популярные + каталог
        // ═══════════════════════════════════════════
        var result = popularDtos
            .Concat(catalogDtos)
            .ToList();

        return PagedResult<PopularProductDto>.Create(
            result,
            totalCatalogCount,
            pageNumber,
            pageSize);
    }

    private IQueryable<OrderItem> GetOrderItemsInUtcDays(DateTime firstDay, DateTime lastDay)
    {
        var startDate = DateTime.SpecifyKind(firstDay.Date, DateTimeKind.Utc);
        var orderItems = _dpContext.OrderItems.Where(item => item.CreatedAt >= startDate);

        // Полночь следующего дня включает последний день целиком.
        // У максимальной даты DateTime следующего дня нет.
        if (lastDay.Date == DateTime.MaxValue.Date)
            return orderItems;

        var endDateExclusive = DateTime.SpecifyKind(lastDay.Date.AddDays(1), DateTimeKind.Utc);
        return orderItems.Where(item => item.CreatedAt < endDateExclusive);
    }

    public async Task<List<Product>> GetLowStockProductsAsync(
        int limit,
        bool includeReserved = true,
        int? categoryId = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var query = _dpContext.Products
            .Include(p => p.Category)
            .Include(p => p.OrderItems)
            .AsQueryable();

        // ✅ Фильтр по категории
        if (categoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == categoryId.Value);
        }

        // ✅ Поиск по названию
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(p => p.Name.Contains(search));
        }

        // ✅ Фильтр по количеству на складе
        if (includeReserved)
        {
            // Учитываем резерв: показываем товары, у которых доступно <= limit
            query = query.Where(p => p.StockQuantity - p.ReservedQuantity <= limit);
        }
        else
        {
            // Только физический остаток
            query = query.Where(p => p.StockQuantity <= limit);
        }

        // ✅ Сортировка: сначала те, которых осталось меньше всего
        return await query
            .OrderBy(p => includeReserved ? p.StockQuantity - p.ReservedQuantity : p.StockQuantity)
            .ThenBy(p => p.Name)
            .ToListAsync(ct);
    }

}

