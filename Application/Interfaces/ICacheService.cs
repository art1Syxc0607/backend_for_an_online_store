using Application.Interfaces.Caching;

namespace Application.Interfaces;

public interface ICacheService
{
    VersionedCacheKey CaptureKey(CacheGroup group, string key);
    bool TryGet<T>(VersionedCacheKey key, out T? value);
    void Set<T>(VersionedCacheKey key, T value, TimeSpan duration);
    void Invalidate(CacheGroup group);
}
