using Application.Interfaces;
using Domain.Entities;
using Domain.Exceptions;

namespace Application.Commands.Order;

internal static class PaymentCompletion
{
    // The caller holds the order lock and commits both changes together.
    public static async Task ApplyAsync(
        Domain.Entities.Order order, Payment payment, string transactionId,
        IProductRepository productRepository, CancellationToken ct)
    {
        var productIds = order.Items.Select(item => item.ProductId).Distinct().OrderBy(id => id).ToList();
        var products = await productRepository.GetByIdsForUpdateAsync(productIds, ct);
        if (products.Count != productIds.Count)
            throw new NotFoundException("Some products from the order were not found");

        order.MarkAsPaid();
        payment.MarkAsPaid(transactionId);
    }
}
