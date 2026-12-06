using Application.Interfaces.Caching;
using MediatR;

namespace Application.Commands.Admin.Review;

public class RemoveReviewResponseCommand : IRequest, ICacheInvalidatingCommand
{
    public int ReviewId { get; init; }
    public int AdminId { get; init; }

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Reviews, CacheGroup.Products];
}
