using Application.Interfaces.Caching;
using MediatR;
using System.ComponentModel.DataAnnotations;

namespace Application.Commands.Cart;

public class CheckoutCommand : IRequest<int>, ICacheInvalidatingCommand // Id of an Order
{
    [Required]
    public int UserId { get; init; }
    [Required]
    public string ShippingAddress { get; init; } = string.Empty;
    [Required]
    public string BaseUrl { get; init; } = string.Empty;

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Products];
}
