using Application.Commands.Admin.Review;
using Application.Commands.Review;
using Application.DTOs.Review;
using Application.Common;
using Application.Queries.Admin.Review;
using Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace WebApi.Controllers.Admin;

[ApiController]
[Route("api/admin/reviews")]
[Authorize(Roles = "Admin")]
public class AdminReviewsController : ControllerBase
{
    private readonly IMediator _mediator;

    public AdminReviewsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    //[HttpGet("{reviewId}")]
    //public async Task<ActionResult<ReviewResponseDto>> GetReviewDetails(int reviewId)
    //{
    //    var query = new GetReviewDetailsQuery
    //    {
    //        ReviewId = reviewId,
    //        AdminId = GetCurrentUserId()
    //    };

    //    var result = await _mediator.Send(query);
    //    return Ok(result);
    //}

    [HttpGet()]
    public async Task<ActionResult<PagedResult<ReviewResponseDto>>> GetAllReviews([FromQuery]
    GetAllReviewsDto dto,
        CancellationToken ct)
    {
        var command = new GetAllReviewsCommand
        {
            IsResponded = dto.IsResponded,
            ProductId = dto.ProductId,
            UserId = dto.UserId,
            SortReviewBy = dto.SortReviewBy,
            Descending = dto.Descending,
            PageNumber = dto.PageNumber,
            PageSize = dto.PageSize,
            SearchTerm = dto.SearchTerm,
            MinRating = dto.MinRating,
            MaxRating = dto.MaxRating,
            Status = dto.Status
        };

        var result = await _mediator.Send(command, ct);
        return Ok(result);
    }

    [HttpGet("{reviewId}")]
    public async Task<ActionResult<ReviewResponseDto>> GetReviewById(int reviewId, CancellationToken ct)
    {
        var command = new GetReviewByIdCommand
        {
            Id = reviewId
        };

        return await _mediator.Send(command, ct);
    }

    [HttpPost("{reviewId}/respond")]
    public async Task<IActionResult> RespondToReview(int reviewId, [FromBody] RespondToReviewDto dto, CancellationToken ct)
    {
        var command = new RespondToReviewCommand
        {
            ReviewId = reviewId,
            AdminId = GetCurrentUserId(),
            Response = dto.Response,
            BaseUrl = $"{Request.Scheme}://{Request.Host}"
        };

        await _mediator.Send(command, ct);
        return Ok(new { message = "Response added successfully" });
    }

    [HttpPut("response")]
    public async Task<IActionResult> UpdateReviewResponse([FromBody] EditAdminResponseToReviewDto dto, CancellationToken ct)
    {
        var command = new UpdateReviewResponseCommand
        {
            ReviewId = dto.ReviewId,
            NewResponse = dto.NewText ?? string.Empty
        };

        await _mediator.Send(command, ct);
        return Ok(new { message = "Response updated successfully" });
    }

    [HttpDelete("{reviewId}/response")]
    public async Task<IActionResult> RemoveReviewResponse(int reviewId, CancellationToken ct)
    {
        var command = new RemoveReviewResponseCommand
        {
            ReviewId = reviewId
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
