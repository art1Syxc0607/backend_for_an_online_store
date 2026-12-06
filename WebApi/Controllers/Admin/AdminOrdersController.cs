using Application.Queries.Admin.Order;
using Application.Commands.Order;
using Application.DTOs.Order;
using Application.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WebApi.DTOs.Order;

namespace WebApi.Controllers.Admin;

[Authorize(Roles = "Admin")]
[Route("api/admin/order")]
[ApiController]
public class AdminOrdersController : ControllerBase
{
    private readonly IMediator _mediator;

    public AdminOrdersController(IMediator mediator)
        => _mediator = mediator;


    [HttpGet]
    public async Task<List<OrderResponseDto>> GetAllOrderOrFiltered([FromQuery] GetAllOrderDto dto, CancellationToken ct)
    {
        var command = new GetAllOrderOrFilteredCommand
        {
            LastDayOfThePeriod = dto.LastDayOfThePeriod,
            FirstDayOfThePeriod = dto.FirstDayOfThePeriod,

            Status = dto.OrderStatus,
            UserId = dto.UserID,
            OrderSortBy = dto.OrderBy,
            SortDesc = dto.SortDesc,
            PageNumber = dto.PageNumber,
            PageSize = dto.PageSize
        };

        return await _mediator.Send(command, ct);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<OrderResponseDto>> GetOrderById(int id, CancellationToken ct)
    {
        var result = await _mediator.Send(new GetAdminOrderByIdQuery { OrderId = id }, ct);

        if (result == null)
            return NotFound();

        return Ok(result);
    }

    [HttpPost("ship/{orderId}")]
    public async Task<IActionResult> ShipOrder(int orderId, CancellationToken ct)
    {
        var command = new InitiateShipmentCommand
        {
            OrderId = orderId,
            BaseUrl = $"{Request.Scheme}://{Request.Host}"
        };

        await _mediator.Send(command, ct);

        return Ok();
    }

    [HttpPost("deliver/{orderId}")]
    public async Task<IActionResult> DeliverOrder(int orderId, CancellationToken ct)
    {
        var command = new DeliverOrderCommand { 
            OrderId = orderId,
            BaseUrl = $"{Request.Scheme}://{Request.Host}"
        };

        await _mediator.Send(command, ct);

        return Ok();
    }


}
