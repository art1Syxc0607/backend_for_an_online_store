using Application.Interfaces.Caching;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.Admin.Product;

public class DeleteAllFilesCommand : IRequest, ICacheInvalidatingCommand
{
    public int ProductId { get; init; }

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Products];
}
