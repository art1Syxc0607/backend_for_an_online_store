using Application.Commands.Order;
using Application.Interfaces;
using Domain.DTOs.Order;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace ApplicationTests.Order;

public class DemoPayOrderCommandHandlerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Repeated_payment_returns_the_same_result_and_consumes_stock_once(bool hasPendingPayment)
    {
        var product = new Domain.Entities.Product("Demo product", 100m, 70m, 5, "Demo product");
        product.TestsSetProduct(42);
        var order = new Domain.Entities.Order(7, "Test address", [new OrderItemDomainDto(product, 2)]);
        order.TestsSetOrder(id: 1);
        var command = new DemoPayOrderCommand(order.Id, order.UserId, "https://localhost");
        var ct = CancellationToken.None;

        var orders = new Mock<IOrderRepository>();
        orders.Setup(repo => repo.GetOrderForUpdateAsync(order.Id, ct)).ReturnsAsync(order);
        var products = new Mock<IProductRepository>();
        products.Setup(repo => repo.GetByIdsForUpdateAsync(It.IsAny<IReadOnlyCollection<int>>(), ct))
            .ReturnsAsync([product]);

        Payment? payment = hasPendingPayment ? new Payment(order, order.TotalAmount, PaymentMethod.Card) : null;
        var payments = new Mock<IPaymentRepository>();
        payments.Setup(repo => repo.GetPendingByOrderIdForUpdateAsync(order.Id, ct)).ReturnsAsync(payment);
        payments.Setup(repo => repo.AddAsync(It.IsAny<Payment>(), ct))
            .Callback<Payment, CancellationToken>((added, _) => payment = added)
            .Returns(Task.CompletedTask);
        payments.Setup(repo => repo.GetByOrderIdAsync(order.Id, ct)).ReturnsAsync(() => payment);

        var unitOfWork = new Mock<IUnitOfWork>();
        var handler = new DemoPayOrderCommandHandler(orders.Object, payments.Object, products.Object,
            unitOfWork.Object, Mock.Of<IEmailTemplateService>(), Mock.Of<IEmailBackgroundService>(),
            NullLogger<DemoPayOrderCommandHandler>.Instance);

        var first = await handler.Handle(command, ct);
        var retry = await handler.Handle(command, ct);

        Assert.True(first.Success);
        Assert.True(retry.Success);
        Assert.NotNull(payment);
        Assert.Equal(payment.TransactionId, first.TransactionId);
        Assert.Equal(first.TransactionId, retry.TransactionId);
        Assert.Equal(200m, payment.Amount);
        Assert.Equal(PaymentStatus.Paid, payment.Status);
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(0, product.ReservedQuantity);
        Assert.Equal(3, product.StockQuantity);
        payments.Verify(repo => repo.AddAsync(It.IsAny<Payment>(), ct),
            hasPendingPayment ? Times.Never() : Times.Once());
        unitOfWork.Verify(unit => unit.SaveChangesAsync(ct), Times.Once);
    }
}
