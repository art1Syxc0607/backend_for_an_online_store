using Application.Commands.Product;
using Application.Common;
using Application.DTOs.Admin.Product;
using Application.DTOs.Product;
using Application.Queries.Admin.Dashboard;
using Application.Queries.Admin.Product;
using Application.Queries.Product;
using Domain.Entities;

namespace Application.Interfaces;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<List<Product>?> GetByIdsAsync(List<int> Ids, CancellationToken ct = default);

    /// <summary>
    /// Locks product rows for the duration of the current transaction.
    /// Rows are locked in ascending Id order to avoid deadlocks.
    /// </summary>
    Task<List<Product>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<int> ids,
        CancellationToken ct = default);

    /// <summary>
    /// Locks a single product row for the duration of the current transaction.
    /// Returns null when the product does not exist.
    /// </summary>
    Task<Product?> GetProductForUpdateAsync(int id, CancellationToken ct = default);

    Task<ProductResponseDto?> GetCatalogProductAsync(int id, CancellationToken ct = default);
    Task<AdminProductDto?> GetAdminProductAsync(int id, CancellationToken ct = default);
    Task<PagedResult<ProductResponseDto>> GetAllProductsAsync(
        int pageNumber, int pageSize, CancellationToken ct = default);
    Task<PagedResult<ProductResponseDto>> GetProductsFilter(
        GetProductsFilterCommand command, CancellationToken ct = default);
    Task<PagedResult<AdminProductDto>> GetAdminProductsAsync(
        GetAdminProductsQuery query, CancellationToken ct = default);
    Task<List<ProductSearchResultDto>> SearchProductsAsync(
        string searchText, int maxResults, CancellationToken ct = default);

    Task<int> AddProductAsync(Product product, CancellationToken ct = default);
    Task DeleteProductAsync(Product product, CancellationToken ct = default);
    Task<bool> ProductExist(int id, CancellationToken ct = default);

    Task<List<Product>> GetLowStockProductsAsync(
        int limit,
        bool includeReserved = true,
        int? categoryId = null,
        string? search = null,
        CancellationToken ct = default);

    Task<(List<PopularProductDto> Items, int TotalCount)>
        GetMostPopularProductsForThePeriodAsync(
            GetMostPopularProductsForThePeriodCommand command,
            CancellationToken ct = default);

    Task<PagedResult<PopularProductDto>> GetMostPopularProductsForThePeriodForUserAsync(
    GetMostPopularProductsForThePeriodForUserCommand command,
    CancellationToken ct = default);

}

