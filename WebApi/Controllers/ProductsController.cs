using Application.Queries.Admin.Dashboard;
using Application.Commands.Product;
using Application.Common;
using Application.DTOs.Order;
using Application.DTOs.Product;
using Application.Enums;
using Application.Interfaces;
using Application.Queries.Product;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using WebApi.DTOs.Product;
using WebApi.Interfaces;

namespace WebApi.Controllers;


[Route("api/products")]  // ← с "s"
[ApiController]
[AllowAnonymous]
public class ProductsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IFileStorageService _fileStorageService;

    public ProductsController(IMediator mediator, IFileStorageService fileStorageService)
    {
        _mediator = mediator;
        _fileStorageService = fileStorageService;

    }

    [HttpGet("popularProducts")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PagedResult<PopularProductDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<PopularProductDto>>> GetMostPopularProductsForThePeriod(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var today = DateTime.UtcNow.Date;

        var command = new GetMostPopularProductsForThePeriodForUserCommand
        {
            LastDayOfThePeriod = today,
            FirstDayOfThePeriod = today.AddDays(-13),
            PageNumber = pageNumber,
            PageSize = pageSize
        };

        var result = await _mediator.Send(command, ct);
        return Ok(result);
    }

    [HttpGet("{productId}")]
    public async Task<ActionResult<ProductResponseDto>> GetProductAsync(int productId, CancellationToken ct)
    {
        var command = new GetProductQuery
        {
            Id = productId
        };

        return await _mediator.Send(command, ct);
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductResponseDto>>> GetAllProductsAsync(CancellationToken ct)
    {
        var command = new GetAllProductsCommand();

        return await _mediator.Send(command, ct);
    }


    // ========== Фильтрация и Поиск, Сортировка, Плагинация ==========
    [HttpGet("filter")]
    public async Task<ActionResult<PagedResult<ProductResponseDto>>> GetProductsFilter([FromQuery] ProductFilterDto dto, CancellationToken ct)
    {
        var command = new GetProductsFilterCommand
        {
            SearchText = dto.SearchText,
            CategoryId = dto.CategoryId,
            PriceLimitMax = dto.PriceLimitMax,
            PriceLimitMin = dto.PriceLimitMin,
            OnlyAvailable = dto.OnlyAvailable,
            PageNumber = dto.PageNumber,
            PageSize = dto.PageSize,       
            SortBy = dto.SortBy,
            SortDesc = dto.SortDesc
        };

        return await _mediator.Send(command, ct);
    }

    private int GetCurrentUserId()
    {
        var claim = User.FindFirst("userId") ?? User.FindFirst(ClaimTypes.NameIdentifier);
        return int.Parse(claim!.Value);
    }
}
