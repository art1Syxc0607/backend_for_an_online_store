namespace Application.Interfaces.Caching;

public interface ICacheInvalidatingCommand
{
    IReadOnlyList<CacheGroup> GroupsToInvalidate { get; }
}
