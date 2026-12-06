using Application.Interfaces.Caching;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.Admin.Category;

public class DeleteCategoryCommand : IRequest, ICacheInvalidatingCommand
{
    public int CategoryId { get; set; }

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Categories, CacheGroup.Products];
}
