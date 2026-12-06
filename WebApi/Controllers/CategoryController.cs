using Application.Commands.Admin.Category;
using Application.Queries.Category;
using Application.DTOs.Category;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Controllers;


[Route("api/categories")]
[ApiController]
public class CategoryController : ControllerBase
{
    private readonly IMediator _mediator;

    public CategoryController(IMediator mediator)
        => _mediator = mediator;

    [HttpGet("{id}")]
    public async Task<ActionResult<CategoryResponseDto>> GetCategoryById(int id, CancellationToken ct)
    {
        var command = new GetCategoryCommand
        {
            Id = id
        };

        return await _mediator.Send(command, ct);
    }

    [HttpGet]
    public async Task<ActionResult<List<CategoryResponseDto>>> GetAllCategories(CancellationToken ct)
    {
        var command = new GetAllCategoriesQueries();

        return await _mediator.Send(command, ct);
    }

}
