using Application.Interfaces.Caching;
using MediatR;

namespace Application.Commands.Review;

public class DeleteReviewCommand : IRequest, ICacheInvalidatingCommand
{
    public int ReviewId { get; set; }
    public int UserId { get; set; }

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Reviews, CacheGroup.Products];
}
