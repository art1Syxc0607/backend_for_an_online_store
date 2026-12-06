using Application.Common;
using Application.DTOs.Product;
using MediatR;

namespace Application.Queries.Admin.Dashboard;

public class GetMostPopularProductsForThePeriodCommand
    : IRequest<PagedResult<PopularProductDto>>
{
    public DateTime LastDayOfThePeriod { get; set; }
    public DateTime FirstDayOfThePeriod { get; set; }
    public int? PageNumber { get; set; } = 1;
    public int? PageSize { get; set; } = 20;
}
