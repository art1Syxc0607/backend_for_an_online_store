using Application.DTOs.Product;
using Application.Interfaces.Caching;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.Review;

public class DeleteReviewFilesCommand : IRequest<DeleteFilesResponseDto>, ICacheInvalidatingCommand
{
    public int ReviewId { get; set; }
    public int UserId { get; set; }
    public List<string> FileUrls { get; init; } = new(); // список URL для удаления

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Reviews, CacheGroup.Products];
}
