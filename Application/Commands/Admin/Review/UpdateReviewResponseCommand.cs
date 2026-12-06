using Application.Interfaces.Caching;
using MediatR;

namespace Application.Commands.Admin.Review;


public class UpdateReviewResponseCommand : IRequest, ICacheInvalidatingCommand
{
    public int ReviewId { get; init; }
    public int AdminId { get; init; }  // ✅ добавили для проверки прав
    public string NewResponse { get; init; } = string.Empty;

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Reviews, CacheGroup.Products];
}
