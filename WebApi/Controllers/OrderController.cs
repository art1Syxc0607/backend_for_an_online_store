using Domain.Entities;
using Application.DTOs.Order;
using Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Application.Queries.Order;
using System.Security.Claims;
using MediatR;
using Application.Commands.Order;
using WebApi.DTOs.Order;
using Microsoft.AspNetCore.Mvc.RazorPages;
//using WebApi.DTOs.Order;

namespace WebApi.Controllers;


[Authorize]
[Route("api/order")]
[ApiController]
public class OrderController : ControllerBase
{
    private readonly IMediator _mediator;

    public OrderController(IMediator mediator)
        => _mediator = mediator;

    [HttpGet("history")]
    public async Task<ActionResult<Application.Common.PagedResult<OrderResponseDto>>> 
        GetOrderHistory([FromQuery] GetUserOrderHistoryDto dto, CancellationToken ct)
    {
        var command = new GetOrderHistoryQuery
        {
            UserId = GetCurrentUserId(),

            LastDayOfThePeriod = dto.LastDayOfThePeriod,
            FirstDayOfThePeriod = dto.FirstDayOfThePeriod,

            Status = dto.OrderStatus,

            OrderSortBy = dto.OrderBy,
            SortDesc = dto.SortDesc,

            PageNumber = dto.PageNumber,
            PageSize = dto.PageSize
        };

        var history = await _mediator.Send(command, ct);

        return history;

    }

    [HttpGet("{orderId}")]
    public async Task<ActionResult<OrderResponseDto>> GetOrder(int orderId, CancellationToken ct)
    {
        var command = new GetOrderQuery
        {
            UserId = GetCurrentUserId(),
            OrderId = orderId
        };

        var result = await _mediator.Send(command, ct);


        return result;
    }


    [HttpPost]
    public async Task<ActionResult<int>> CreateOrder([FromBody] CreateOrderDto dto, CancellationToken ct)
    {
        var command = new CreateOrderCommand
        {
            UserId = GetCurrentUserId(),
            Items = dto.Items,
            ShippingAddress = dto.ShippingAddress,

            BaseUrl = $"{Request.Scheme}://{Request.Host}" // ✅ Из HTTP-запроса
        };

        var result = await _mediator.Send(command, ct);

        return result;
    }


    [HttpPost("{orderId:int:min(1)}/demo-pay")]
    public async Task<ActionResult<PaymentConfirmation>> DemoPay(int orderId, CancellationToken ct)
    {
        var command = new DemoPayOrderCommand(orderId, GetCurrentUserId(), $"{Request.Scheme}://{Request.Host}");
        return Ok(await _mediator.Send(command, ct));
    }

    [HttpPost("initiate")]
    public async Task<ActionResult<PaymentResult>> InitiatePayment([FromBody] InitiatePaymentDto dto, CancellationToken ct)
    {
        var command = new InitiatePaymentCommand
        {
            UserId = GetCurrentUserId(),
            OrderId = dto.OrderId,
            Method = dto.Method,
            //ReturnUrl = dto.ReturnUrl
        };

        var result = await _mediator.Send(command, ct);

        if (!result.Success)
            return BadRequest(new { error = result.ErrorMessage });

        return Ok(result);
    }

    [Authorize(Roles = "User")]
    [HttpPost("receive/{orderId}")]
    public async Task<IActionResult> ReceiveOrder(int orderId, CancellationToken ct)
    {
        var command = new ReceiveOrderCommand { 
            OrderId = orderId, 
            UserId = GetCurrentUserId(),
            BaseUrl = $"{Request.Scheme}://{Request.Host}"
        };

        await _mediator.Send(command, ct);

        return Ok();
    }

    [HttpPost("confirm")]
    public async Task<ActionResult<PaymentConfirmation>> ConfirmPayment([FromBody] ConfirmPaymentDto dto, CancellationToken ct)
    {
        var command = new ConfirmPaymentCommand
        {
            PaymentIntentId = dto.PaymentIntentId,
            UserId = GetCurrentUserId(),
            BaseUrl = $"{Request.Scheme}://{Request.Host}"
        };

        var result = await _mediator.Send(command, ct);

        if (!result.Success)
            return BadRequest(new { error = result.ErrorMessage });

        return Ok(result);
    }

    [HttpPut("Cancel")]
    public async Task<IActionResult> CancelOrder([FromBody] CancelOrderDto dto, CancellationToken ct)
    {
        var command = new CancelOrderCommand
        {
            UserId = GetCurrentUserId(),
            OrderId = dto.OrderId,
        };

        await _mediator.Send(command, ct);

        return NoContent();
    }

    private int GetCurrentUserId()
    {
        var claim = User.FindFirst("userId") ?? User.FindFirst(ClaimTypes.NameIdentifier);
        return int.Parse(claim!.Value);
    }
}
