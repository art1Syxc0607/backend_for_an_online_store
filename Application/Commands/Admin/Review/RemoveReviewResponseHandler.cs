using Application.Interfaces;
using Domain.Entities;
using Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Commands.Admin.Review;


public class RemoveReviewResponseHandler : IRequestHandler<RemoveReviewResponseCommand>
{
    private readonly IReviewRepository _reviewRepository;
    private readonly ILogger<RemoveReviewResponseHandler> _logger;
    private readonly IUnitOfWork _unitOfWork;

    public RemoveReviewResponseHandler(IReviewRepository reviewRepository,
        ILogger<RemoveReviewResponseHandler> logger,
        IUnitOfWork unitOfWork)
    {
        _reviewRepository = reviewRepository;
        _logger = logger;
        _unitOfWork = unitOfWork;
    }

    public async Task Handle(RemoveReviewResponseCommand command, CancellationToken ct)
    {
        var review = await _reviewRepository.GetReviewByIdAsync(command.ReviewId, ct);
        if (review == null)
            throw new NotFoundException("Review not found");

        if (review.AdminResponse == null)
            throw new DomainException("No response to remove");

        review.RemoveAdminResponse();

        // Сохраняем в транзакции с оптимистической блокировкой (xmin).
        // При конфликте с другим администратором → DbUpdateConcurrencyException → middleware мапит в 409.
        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
            await _unitOfWork.CommitTransactionAsync(ct);
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            _logger.LogWarning(ex, "Conflict removing response from review {ReviewId}", review.Id);
            throw;
        }


        _logger.LogInformation(
           "Admin {AdminId} removed response from review {ReviewId}",
           command.AdminId, review.Id);

    }
}
