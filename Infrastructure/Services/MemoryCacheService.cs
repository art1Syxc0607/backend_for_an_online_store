using System.Collections.Concurrent;
using Application.Interfaces;
using Application.Interfaces.Caching;
using Microsoft.Extensions.Caching.Memory;

public class MemoryCacheService(IMemoryCache cache) : ICacheService
{
    private readonly ConcurrentDictionary<CacheGroup, long> _versions = new();

    public VersionedCacheKey CaptureKey(CacheGroup group, string key)
        => new(group, _versions.GetOrAdd(group, 0), key);

    public bool TryGet<T>(VersionedCacheKey key, out T? value)
        => cache.TryGetValue(key, out value);

    public void Set<T>(VersionedCacheKey key, T value, TimeSpan duration)
        => cache.Set(key, value, duration);

    public void Invalidate(CacheGroup group)
        => _versions.AddOrUpdate(group, 1, static (_, version) => version + 1);
}
