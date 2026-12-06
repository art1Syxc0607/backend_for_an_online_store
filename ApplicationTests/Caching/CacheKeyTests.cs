using Application.Commands.Cart;
using Application.Commands.Order;
using Application.Commands.Product;
using Application.Interfaces.Caching;
using Application.Queries.Admin.Dashboard;
using Application.Queries.Product;
using Application.Queries.Review;
using FluentAssertions;
using Xunit;

namespace ApplicationTests.Caching;

public class CacheKeyTests
{
    [Fact]
    public void Only_storefront_popular_products_query_is_cached()
    {
        Assert.IsNotAssignableFrom<ICacheableQuery>(new GetMostPopularProductsForThePeriodCommand());
        var storefront = Assert.IsAssignableFrom<ICacheableQuery>(new GetMostPopularProductsForThePeriodForUserCommand());
        Assert.Equal(CacheGroup.Products, storefront.Group);
    }

    [Fact]
    public void Review_keys_preserve_both_timestamp_boundaries()
    {
        var day = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var next = day.AddTicks(1);
        Assert.NotEqual(new GetProductReviewsQuery { FromDate = day }.CacheKey,
            new GetProductReviewsQuery { FromDate = next }.CacheKey);
        Assert.NotEqual(new GetProductReviewsQuery { ToDate = day }.CacheKey,
            new GetProductReviewsQuery { ToDate = next }.CacheKey);
    }

    [Fact]
    public void Order_transitions_invalidate_catalog_and_popularity()
    {
        ICacheInvalidatingCommand[] commands = [new CreateOrderCommand(), new CheckoutCommand(),
            new ConfirmPaymentCommand(), new CancelOrderCommand(), new InitiateShipmentCommand(),
            new DeliverOrderCommand(), new ReceiveOrderCommand()];
        foreach (var command in commands)
            Assert.Contains(CacheGroup.Products, command.GroupsToInvalidate);
    }

    [Fact]
    public void GetAllProducts_DifferentPages_ShouldHaveDifferentKeys()
    {
        var firstPage = new GetAllProductsCommand { PageNumber = 1, PageSize = 20 };
        var secondPage = new GetAllProductsCommand { PageNumber = 2, PageSize = 20 };

        firstPage.CacheKey.Should().NotBe(secondPage.CacheKey);
    }

    [Fact]
    public void GetAllProducts_ShouldNormalizePageAndSize()
    {
        var defaults = new GetAllProductsCommand();
        var explicitValues = new GetAllProductsCommand { PageNumber = 1, PageSize = 20 };
        var oversized = new GetAllProductsCommand { PageNumber = 1, PageSize = 500 };
        var clamped = new GetAllProductsCommand { PageNumber = 1, PageSize = 50 };

        defaults.CacheKey.Should().Be(explicitValues.CacheKey);
        oversized.CacheKey.Should().Be(clamped.CacheKey);
    }

    [Fact]
    public void GetProductsFilter_DifferentOnlyAvailable_ShouldHaveDifferentKeys()
    {
        var onlyAvailable = new GetProductsFilterCommand { OnlyAvailable = true };
        var withoutFilter = new GetProductsFilterCommand { OnlyAvailable = false };

        onlyAvailable.CacheKey.Should().NotBe(withoutFilter.CacheKey);
    }

    [Fact]
    public void GetProductsFilter_ShouldNormalizePaginationAndSearch()
    {
        var nullPagination = new GetProductsFilterCommand { PageNumber = null, PageSize = null };
        var explicitPagination = new GetProductsFilterCommand { PageNumber = 1, PageSize = 20 };
        var upperCaseSearch = new GetProductsFilterCommand { SearchText = "IPHONE" };
        var lowerCaseSearch = new GetProductsFilterCommand { SearchText = "iphone" };

        nullPagination.CacheKey.Should().Be(explicitPagination.CacheKey);
        upperCaseSearch.CacheKey.Should().Be(lowerCaseSearch.CacheKey);
    }

    [Fact]
    public void CheckoutCommand_ShouldInvalidateProductCaches()
    {
        var command = new CheckoutCommand
        {
            UserId = 1,
            ShippingAddress = "Test address",
            BaseUrl = "http://localhost"
        };

        command.Should().BeAssignableTo<ICacheInvalidatingCommand>();
        command.GroupsToInvalidate.Should().Contain(CacheGroup.Products);
    }

}
