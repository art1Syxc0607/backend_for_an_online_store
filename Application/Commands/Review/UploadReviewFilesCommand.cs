using Application.DTOs.File;
using Application.Interfaces.Caching;
using MediatR;

namespace Application.Commands.Review;

public class UploadReviewFilesCommand : IRequest<List<FileUploadResponseDto>>, ICacheInvalidatingCommand
{
    public int ReviewId { get; init; }
    public int UserId { get; init; }  // ✅ добавили для проверки владельца
    public List<FileUploadDto> Files { get; init; } = new();

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Reviews, CacheGroup.Products];
}
