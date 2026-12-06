using Application.DTOs.Order;
using Application.Interfaces.Caching;
using MediatR;

namespace Application.Commands.Order;

public sealed record DemoPayOrderCommand(int OrderId, int UserId, string BaseUrl)
    : IRequest<PaymentConfirmation>, ICacheInvalidatingCommand
{
    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Products];
}
