// InfrastructureTests/Repositories/ProductRepositoryTests.cs
using Application.Common;
using Application.Commands.Admin.Category;
using Application.DTOs.Product;
using Application.Enums;
using Application.Interfaces.Caching;
using Application.Queries.Admin.Dashboard;
using Application.Queries.Admin.Product;
using Application.Queries.Product;
using Castle.Core.Logging;
using Domain.DTOs.Order;
using Domain.Entities;
using Domain.Enums;
using FluentAssertions;
using Infrastructure.Repositories;
using InfrastructureTests.Common;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace InfrastructureTests.Repositories;

public class ProductRepositoryTests : IClassFixture<TestDatabaseFixture>
{
    private readonly TestDatabaseFixture _fixture;
    private readonly ProductRepository _repository;

    public ProductRepositoryTests(TestDatabaseFixture fixture)
    {
        _fixture = fixture;
        _repository = new ProductRepository(_fixture.Context);
    }

    [Fact]
    public async Task AddProductAsync_ShouldAddProduct()
    {
        // Arrange
        var product = new Product("iPhone", 999.99m, 900.99m, 10, "Latest iPhone");

        // Act
        await _repository.AddProductAsync(product);
        await _fixture.Context.SaveChangesAsync();

        // Assert
        var saved = await _fixture.Context.Products.FirstOrDefaultAsync(p => p.Name == "iPhone");
        saved.Should().NotBeNull();
        saved!.Price.Should().Be(999.99m);
    }

    [Fact]
    public async Task GetByIdAsync_WhenProductExists_ShouldReturnProduct()
    {
        // Arrange
        var product = new Product("iPhone", 999.99m, 900.99m, 10, "Latest iPhone");
        await _repository.AddProductAsync(product);
        await _fixture.Context.SaveChangesAsync();

        // Act
        var result = await _repository.GetByIdAsync(product.Id);

        // Assert
        result.Should().NotBeNull();
        result!.Name.Should().Be("iPhone");
    }

    [Fact]
    public async Task GetByIdsAsync_WhenProductsExist_ShouldReturnAllProducts()
    {
        // Arrange
        var products = new List<Product>
        {
            new Product("iPhone", 999.99m, 900.99m, 10, "Latest iPhone"),
            new Product("AirPods", 1099.99m, 900.99m, 20, "Wireless headphones")
        };

        foreach (var p in products)
            await _repository.AddProductAsync(p);

        await _fixture.Context.SaveChangesAsync();

        var ids = products.Select(p => p.Id).ToList();

        // Act
        var result = await _repository.GetByIdsAsync(ids);

        // Assert
        result.Should().HaveCount(2);
        result.Should().Contain(p => p.Name == "iPhone");
        result.Should().Contain(p => p.Name == "AirPods");
    }

    [Fact]
    public async Task SaveChangesAsync_PersistsTrackedProductUpdates()
    {
        // Arrange
        var product = new Product("iPhone", 999.99m, 900.99m, 10, "Latest iPhone");
        await _repository.AddProductAsync(product);
        await _fixture.Context.SaveChangesAsync();

        // Act
        product.UpdateDetails(name: "iPhone Pro", price: 1299.99m);
        await _fixture.Context.SaveChangesAsync();

        // Assert
        var updated = await _fixture.Context.Products.FirstOrDefaultAsync(p => p.Id == product.Id);
        updated!.Name.Should().Be("iPhone Pro");
        updated!.Price.Should().Be(1299.99m);
    }

    [Fact]
    public async Task DeleteProductAsync_ShouldDeleteProduct()
    {
        // Arrange
        var product = new Product("iPhone", 999.99m, 900.99m, 10, "Latest iPhone");
        await _repository.AddProductAsync(product);
        await _fixture.Context.SaveChangesAsync();

        // Act
        await _repository.DeleteProductAsync(product);
        await _fixture.Context.SaveChangesAsync();

        // Assert
        var deleted = await _fixture.Context.Products.FirstOrDefaultAsync(p => p.Id == product.Id);
        deleted.Should().BeNull();
    }

    [Fact]
    public async Task PopularProductsReport_UsesInclusiveDaysStablePagesAndReviewStats()
    {
        var db = _fixture.Context;
        var day = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var user = new User("report-buyer@example.test", "password-hash", "ReportBuyer");
        var first = new Product("First report product", 100m, 70m, 10, "Report product");
        var second = new Product("Second report product", 100m, 70m, 10, "Report product");
        var outside = new Product("Product outside report period", 100m, 70m, 10, "Report product");
        db.AddRange(user, first, second, outside);
        await db.SaveChangesAsync();

        var firstOrder = new Order(user.Id, "Test address", [new OrderItemDomainDto(first, 2)]);
        firstOrder.Cancel();
        var secondOrder = new Order(user.Id, "Test address", [new OrderItemDomainDto(second, 4)]);
        var outsideOrder = new Order(user.Id, "Test address", [new OrderItemDomainDto(outside, 8)]);
        db.Orders.AddRange(secondOrder, firstOrder, outsideOrder);
        db.Entry(firstOrder.Items.Single()).Property(item => item.CreatedAt).CurrentValue = day;
        db.Entry(secondOrder.Items.Single()).Property(item => item.CreatedAt).CurrentValue = day.AddHours(23);
        db.Entry(outsideOrder.Items.Single()).Property(item => item.CreatedAt).CurrentValue = day.AddDays(1);
        db.Reviews.Add(new Review(user, first, "Good product", 4, isVerifiedPurchase: true));
        await db.SaveChangesAsync();

        var query = new GetMostPopularProductsForThePeriodCommand
        {
            FirstDayOfThePeriod = day,
            LastDayOfThePeriod = day,
            PageNumber = 1,
            PageSize = 1
        };
        var pageOne = await _repository.GetMostPopularProductsForThePeriodAsync(query);
        query.PageNumber = 2;
        var pageTwo = await _repository.GetMostPopularProductsForThePeriodAsync(query);

        Assert.Equal(2, pageOne.TotalCount);
        var firstResult = Assert.Single(pageOne.Items);
        Assert.Equal(first.Id, firstResult.ProductId);
        Assert.Equal(2, firstResult.TotalPurchases);
        Assert.Equal(1, firstResult.AmountOfCancelledForThePeriod);
        Assert.Equal(4d, firstResult.AverageRating);
        Assert.Equal(1, firstResult.ReviewCount);

        var secondResult = Assert.Single(pageTwo.Items);
        Assert.Equal(second.Id, secondResult.ProductId);
        Assert.Equal(4, secondResult.TotalPurchases);
        Assert.Equal(0d, secondResult.AverageRating);
        Assert.Equal(0, secondResult.ReviewCount);
    }

    [Fact]
    public async Task ProductReadModels_ReturnCategoryAndStatisticsWithStablePaging()
    {
        using var fixture = new TestDatabaseFixture();
        var db = fixture.Context;
        var repository = new ProductRepository(db);
        var category = new Category("Phones");
        var buyer = new User("buyer@example.test", "password-hash", "Buyer");
        var reviewer = new User("reviewer@example.test", "password-hash", "Reviewer");
        db.AddRange(category, buyer, reviewer);
        await db.SaveChangesAsync();

        var first = new Product("First phone", 100m, 70m, 10, "Phone", category.Id);
        var second = new Product("Second phone", 100m, 70m, 10, "Phone", category.Id);
        db.Products.AddRange(first, second);
        await db.SaveChangesAsync();

        var order = new Order(buyer.Id, "Test address", [new OrderItemDomainDto(first, 2)]);
        order.MarkAsPaid();
        var hidden = new Review(reviewer, first, "Hidden review", 1, isVerifiedPurchase: false);
        db.AddRange(order, hidden, new Review(buyer, first, "Public review", 5, isVerifiedPurchase: true));
        db.Entry(hidden).Property(review => review.Status).CurrentValue = ReviewStatus.Hidden;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var catalogProduct = await repository.GetCatalogProductAsync(first.Id);
        Assert.NotNull(catalogProduct);
        Assert.Equal("Phones", catalogProduct.CategoryName);
        Assert.Equal(5d, catalogProduct.AverageRating);
        Assert.Equal(1, catalogProduct.CountOfReviews);
        Assert.Equal(1, catalogProduct.CountOfOrdersContainThisProduct);
        Assert.Equal(2, catalogProduct.AmountOfPaid);

        var adminProduct = await repository.GetAdminProductAsync(first.Id);
        Assert.NotNull(adminProduct);
        Assert.Equal("Phones", adminProduct.CategoryName);
        Assert.Equal(3d, adminProduct.AverageRating);
        Assert.Equal(2, adminProduct.CountOfReviews);

        var adminPage = await repository.GetAdminProductsAsync(
            new GetAdminProductsQuery { PageNumber = 0, PageSize = 100 });
        Assert.Equal(1, adminPage.PageNumber);
        Assert.Equal(50, adminPage.PageSize);
        Assert.All(adminPage.Items, product => Assert.Equal("Phones", product.CategoryName));

        var firstPage = await repository.GetProductsFilter(new GetProductsFilterCommand
            { SearchText = "PHONE", PageNumber = 1, PageSize = 1, SortBy = SortProductBy.Price });
        var secondPage = await repository.GetProductsFilter(new GetProductsFilterCommand
            { SearchText = "phone", PageNumber = 2, PageSize = 1, SortBy = SortProductBy.Price });
        Assert.Equal(first.Id, Assert.Single(firstPage.Items).Id);
        Assert.Equal(second.Id, Assert.Single(secondPage.Items).Id);
        Assert.Contains(CacheGroup.Products, new UpdateCategoryCommand().GroupsToInvalidate);
    }

    [Fact]
    public async Task StorefrontPopularProducts_AppendsCatalogAndCountsOnlyApprovedReviews()
    {
        using var fixture = new TestDatabaseFixture();
        var db = fixture.Context;
        var repository = new ProductRepository(db);
        var day = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var buyer = new User("storefront-buyer@example.test", "password-hash", "StorefrontBuyer");
        var reviewer = new User("storefront-reviewer@example.test", "password-hash", "StorefrontReviewer");
        var firstPopular = new Product("First popular", 100m, 70m, 10, "Report product");
        var secondPopular = new Product("Second popular", 100m, 70m, 10, "Report product");
        var firstCatalog = new Product("First catalog", 100m, 70m, 10, "Report product");
        var secondCatalog = new Product("Second catalog", 100m, 70m, 10, "Report product");
        db.AddRange(buyer, reviewer, firstPopular, secondPopular, firstCatalog, secondCatalog);
        db.Entry(firstCatalog).Property(product => product.CreatedAt).CurrentValue = day;
        db.Entry(secondCatalog).Property(product => product.CreatedAt).CurrentValue = day;
        await db.SaveChangesAsync();

        var firstOrder = new Order(buyer.Id, "Test address", [new OrderItemDomainDto(firstPopular, 2)]);
        var secondOrder = new Order(buyer.Id, "Test address", [new OrderItemDomainDto(secondPopular, 2)]);
        var outsideOrder = new Order(buyer.Id, "Test address", [new OrderItemDomainDto(secondCatalog, 10)]);
        db.Orders.AddRange(secondOrder, firstOrder, outsideOrder);
        db.Entry(firstOrder.Items.Single()).Property(item => item.CreatedAt).CurrentValue = day;
        db.Entry(secondOrder.Items.Single()).Property(item => item.CreatedAt).CurrentValue = day.AddHours(23);
        db.Entry(outsideOrder.Items.Single()).Property(item => item.CreatedAt).CurrentValue = day.AddDays(1);

        var hidden = new Review(reviewer, firstPopular, "Hidden review", 1, isVerifiedPurchase: false);
        db.Reviews.AddRange(new Review(buyer, firstPopular, "Public review", 5, isVerifiedPurchase: false), hidden);
        db.Entry(hidden).Property(review => review.Status).CurrentValue = ReviewStatus.Hidden;
        await db.SaveChangesAsync();

        Task<PagedResult<PopularProductDto>> GetPageAsync(int pageNumber)
            => repository.GetMostPopularProductsForThePeriodForUserAsync(new()
            {
                FirstDayOfThePeriod = day,
                LastDayOfThePeriod = day,
                PageNumber = pageNumber,
                PageSize = 3
            });

        var firstPage = await GetPageAsync(1);
        var secondPage = await GetPageAsync(2);
        var outOfRangePage = await GetPageAsync(int.MaxValue);

        Assert.Equal(4, firstPage.TotalCount);
        Assert.Equal(new[] { firstPopular.Id, secondPopular.Id, firstCatalog.Id },
            firstPage.Items.Select(product => product.ProductId));
        Assert.Equal(5d, firstPage.Items[0].AverageRating);
        Assert.Equal(1, firstPage.Items[0].ReviewCount);
        var lastProduct = Assert.Single(secondPage.Items);
        Assert.Equal(secondCatalog.Id, lastProduct.ProductId);
        Assert.Equal(0, lastProduct.PresenceInOrders);
        Assert.Empty(outOfRangePage.Items);
        Assert.Equal(4, outOfRangePage.TotalCount);
    }
}
