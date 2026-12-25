using Application.DTOs.Category;
using MediatR;
using Application.Interfaces.Caching;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.Admin.Category;

public class AddCategoryCommand : IRequest<int>, ICacheInvalidatingCommand
{
    public string Name { get;  set; } = string.Empty;
    public string? Description { get;  set; }

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Categories];
}
