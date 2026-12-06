using Application.Interfaces.Caching;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.Order;

public class ReceiveOrderCommand : IRequest, ICacheInvalidatingCommand
{
    public int OrderId { get; set; }
    public int UserId { get; set; }
    public string BaseUrl { get; set; } = string.Empty;

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Products];
}
