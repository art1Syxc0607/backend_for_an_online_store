using Application.Behaviors;
using Application.Commands.Order;
using Application.Interfaces.Caching;
using Application.Queries.Product;
using MediatR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ApplicationTests.Services;

public class MemoryCacheServiceTests : IDisposable
{
    private readonly MemoryCache _memory = new(new MemoryCacheOptions());
    private readonly MemoryCacheService _cache;

    public MemoryCacheServiceTests() => _cache = new MemoryCacheService(_memory);

    public void Dispose() => _memory.Dispose();

    [Fact]
    public async Task Late_product_read_cannot_repopulate_the_current_generation()
    {
        var query = new GetProductQuery { Id = 42 };
        var reader = new CachingBehavior<GetProductQuery, string>(
            _cache, NullLogger<CachingBehavior<GetProductQuery, string>>.Instance);
        var writer = new CacheInvalidationBehavior<CancelOrderCommand, Unit>(
            _cache, NullLogger<CacheInvalidationBehavior<CancelOrderCommand, Unit>>.Instance);

        var snapshotRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var price = "100";
        var firstRead = reader.Handle(query, async _ =>
        {
            var snapshot = price;
            snapshotRead.SetResult();
            await resume.Task;
            return snapshot;
        }, default);

        await snapshotRead.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await writer.Handle(new CancelOrderCommand(), _ =>
            {
                price = "120";
                return Task.FromResult(Unit.Value);
            }, default);
        }
        finally
        {
            resume.SetResult();
        }

        Assert.Equal("100", await firstRead);
        Assert.Equal("120", await reader.Handle(query, _ => Task.FromResult(price), default));
        Assert.Equal("120", await reader.Handle(query, _ => throw new Exception("Expected a cache hit"), default));
    }

    [Fact]
    public void Invalidation_preserves_other_groups()
    {
        var product = _cache.CaptureKey(CacheGroup.Products, "1");
        var category = _cache.CaptureKey(CacheGroup.Categories, "1");
        _cache.Set(product, "phone", TimeSpan.FromMinutes(1));
        _cache.Set(category, "electronics", TimeSpan.FromMinutes(1));

        _cache.Invalidate(CacheGroup.Products);

        Assert.False(_cache.TryGet<string>(_cache.CaptureKey(CacheGroup.Products, "1"), out _));
        Assert.True(_cache.TryGet<string>(_cache.CaptureKey(CacheGroup.Categories, "1"), out var value));
        Assert.Equal("electronics", value);
    }

    [Fact]
    public async Task Entries_expire_within_the_same_generation()
    {
        var key = _cache.CaptureKey(CacheGroup.Products, "1");
        _cache.Set(key, "phone", TimeSpan.FromMilliseconds(50));
        await Task.Delay(150);
        Assert.False(_cache.TryGet<string>(key, out _));
    }
}
