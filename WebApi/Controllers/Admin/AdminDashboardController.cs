using Application.Queries.Admin.Dashboard;
using Application.Commands.Admin;
using Application.Commands.Order;
using Application.DTOs.Admin.Order;
using Application.DTOs.Order;
using Application.DTOs.Product;
using Application.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static System.Runtime.InteropServices.JavaScript.JSType;
using Application.Common;

namespace WebApi.Controllers.Admin;

[Authorize(Roles = "Admin")]
[Route("api/admin/dashboard")]
[ApiController]
public class AdminDashboardController : ControllerBase
{
    private readonly IMediator _mediator;

    public AdminDashboardController(IMediator mediator)
        => _mediator = mediator;


    [HttpGet("numberOfNewOrdersForThePeriod")]
    public async Task<NumberOfNewOrdersForThePeriodResponseDto> NumberOfNewOrders([FromQuery] DateTime lastDayOfThePriod, 
        [FromQuery] DateTime firstDayOfThePriod,
        CancellationToken ct)
    {
        var command = new GetNumberOfNewOrdersForThePeriodCommand
        {
            LastDayOfThePriod = lastDayOfThePriod,
            FirstDayOfThePriod = firstDayOfThePriod
        };

        return await _mediator.Send(command, ct);
    }

    [HttpGet("revenue")]
    public async Task<RevenueForThePeriodDto> RevenueForThePeriod([FromQuery] DateTime lastDayOfThePriod,
        [FromQuery] DateTime firstDayOfThePriod,
        CancellationToken ct)
    {
        var command = new GetRevenueForThePeriodCommand
        {
            LastDayOfThePriod = lastDayOfThePriod,
            FirstDayOfThePriod = firstDayOfThePriod
        };

        return await _mediator.Send(command, ct);
    }

    [HttpGet("popularProducts")]
    public async Task<PagedResult<PopularProductDto>> GetMostPopularProductsForThePeriod([FromQuery] DateTime firstDayOfThePriod,
        [FromQuery] DateTime lastDayOfThePriod, [FromQuery] int? pageNumber = 1, 
        [FromQuery] int? pageSize = 20,
        CancellationToken ct = default)
    {
        var command = new GetMostPopularProductsForThePeriodCommand
        {          
            LastDayOfThePeriod = lastDayOfThePriod,
            FirstDayOfThePeriod = firstDayOfThePriod,
            PageNumber = pageNumber,
            PageSize = pageSize
        };

        return await _mediator.Send(command, ct);

    }
}
