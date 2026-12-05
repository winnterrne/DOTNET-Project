using System.Security.Claims;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DFGymCenter.API.Controllers;

[Route("api/reviews")]
public class ReviewsController : ApiControllerBase
{
    private readonly IReviewService _reviewService;

    public ReviewsController(IReviewService reviewService)
    {
        _reviewService = reviewService;
    }

    [HttpGet("trainers/{id:guid}")]
    [HttpGet("trainer/{id:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<TrainerReviewSummaryDto>> GetTrainerReviews(Guid id, CancellationToken cancellationToken)
    {
        var summary = await _reviewService.GetTrainerReviewsAsync(id, cancellationToken);
        return Ok(summary);
    }

    [HttpGet("classes/{id:guid}")]
    [HttpGet("class/{id:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<ClassReviewSummaryDto>> GetClassReviews(Guid id, CancellationToken cancellationToken)
    {
        var summary = await _reviewService.GetClassReviewsAsync(id, cancellationToken);
        return Ok(summary);
    }

    [HttpGet("me")]
    [Authorize(Roles = "TRAINER,ADMIN,Trainer,Admin")]
    public async Task<ActionResult<TrainerReviewSummaryDto>> GetMyReviews(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var summary = await _reviewService.GetMyTrainerReviewsAsync(userId.Value, cancellationToken);
        return Ok(summary);
    }

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<ReviewDto>> SubmitReview([FromBody] CreateReviewRequest request, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var review = await _reviewService.SubmitReviewAsync(userId.Value, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, review);
    }

    private Guid? GetCurrentUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? User.FindFirst("sub")?.Value
                    ?? User.FindFirst("id")?.Value;

        return Guid.TryParse(claim, out var guid) ? guid : null;
    }
}
