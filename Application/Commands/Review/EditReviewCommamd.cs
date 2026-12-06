using Application.Interfaces.Caching;
using MediatR;

namespace Application.Commands.Review;

public class EditReviewCommamd : IRequest, ICacheInvalidatingCommand
{
    public int ReviewId { get; set; }
    public int UserId { get; init; }
    public string? NewText { get; init; }
    public int? NewRating { get; init; } // 1-5 stars

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Reviews, CacheGroup.Products];
}
