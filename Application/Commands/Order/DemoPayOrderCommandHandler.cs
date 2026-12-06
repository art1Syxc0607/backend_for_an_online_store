using Application.DTOs.Order;
using Application.Interfaces;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Commands.Order;

public sealed class DemoPayOrderCommandHandler(
    IOrderRepository orderRepository,
    IPaymentRepository paymentRepository,
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    IEmailTemplateService emailTemplateService,
    IEmailBackgroundService emailBackgroundService,
    ILogger<DemoPayOrderCommandHandler> logger)
    : IRequestHandler<DemoPayOrderCommand, PaymentConfirmation>
{
    public async Task<PaymentConfirmation> Handle(DemoPayOrderCommand command, CancellationToken ct)
    {
        await unitOfWork.BeginTransactionAsync(ct);

        Domain.Entities.Order order;
        Payment payment;
        try
        {
            order = await orderRepository.GetOrderForUpdateAsync(command.OrderId, ct)
                ?? throw new NotFoundException("Order", command.OrderId);

            if (order.UserId != command.UserId)
                throw new UnauthorizedAccessException("This order doesn't belong to you");

            if (order.Status != OrderStatus.Pending)
            {
                var existing = await paymentRepository.GetByOrderIdAsync(order.Id, ct);
                if (existing?.Status != PaymentStatus.Paid)
                    throw new DomainException($"Cannot pay for an order in status '{order.Status}'.");

                await unitOfWork.CommitTransactionAsync(ct);
                return new PaymentConfirmation
                {
                    Success = true,
                    TransactionId = existing.ExternalTransactionId ?? existing.TransactionId
                };
            }

            // Reuse a payment already initiated through the two-step demo API.
            var pending = await paymentRepository.GetPendingByOrderIdForUpdateAsync(order.Id, ct);
            payment = pending ?? new Payment(order, order.TotalAmount, PaymentMethod.Card, $"demo_{Guid.NewGuid():N}");

            await PaymentCompletion.ApplyAsync(order, payment, payment.TransactionId, productRepository, ct);
            if (pending == null)
                await paymentRepository.AddAsync(payment, ct);

            await unitOfWork.SaveChangesAsync(ct);
            await unitOfWork.CommitTransactionAsync(ct);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }

        try
        {
            var email = emailTemplateService.CreatePaymentConfirmationEmail(order, order.User, payment, command.BaseUrl);
            await emailBackgroundService.Enqueue(email);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to queue demo payment confirmation for order {OrderId}", order.Id);
        }

        return new PaymentConfirmation { Success = true, TransactionId = payment.TransactionId };
    }
}
