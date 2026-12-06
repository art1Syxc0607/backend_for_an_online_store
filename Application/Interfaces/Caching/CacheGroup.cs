namespace Application.Interfaces.Caching;

public enum CacheGroup
{
    Products,
    Categories,
    Reviews
}

public readonly record struct VersionedCacheKey(CacheGroup Group, long Version, string Key);
