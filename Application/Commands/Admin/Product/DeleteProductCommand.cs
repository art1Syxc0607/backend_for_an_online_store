using MediatR;
using Application.Interfaces.Caching;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.Admin.Product;

public class DeleteProductCommand : IRequest, ICacheInvalidatingCommand
{
    public int Id { get; set; }

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Products, CacheGroup.Reviews];
}
