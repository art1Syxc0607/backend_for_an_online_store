using Application.DTOs.File;
using Application.Interfaces.Caching;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.Review;

public class AddReviewCommand : IRequest<int>, ICacheInvalidatingCommand
{
    public int UserId { get; init; }
    public int ProductId { get; init; }
    public string Text { get; init; } = string.Empty;
    public int Rating { get; init; } // 1-5 stars

    public List<FileUploadDto>? Files { get; init; }

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Reviews, CacheGroup.Products];
}
