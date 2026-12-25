using Application.Interfaces.Caching;
using System.ComponentModel.DataAnnotations;
using Application.DTOs.Order;
using MediatR;

namespace Application.Commands.Order;



public class CreateOrderCommand : IRequest<int>, ICacheInvalidatingCommand
{
    [Required]
    public List<CreateOrderItemDto> Items { get; init; } = new();
    [Required]
    public int UserId { get; init; }
    [Required]
    public string ShippingAddress { get; init; } = string.Empty;
    [Required]
    public string BaseUrl { get; set; } = string.Empty; // ✅ Из контроллера

    public IReadOnlyList<CacheGroup> GroupsToInvalidate => [CacheGroup.Products];
}
