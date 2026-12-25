using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Application.Interfaces;
using Domain.Exceptions;
using MediatR;

namespace Application.Commands.Cart;

// 3. Установить точное количество
public class UpdateCartItemQuantityHandler : IRequestHandler<UpdateCartItemQuantityCommand>
{
    private readonly ICartRepository _cartRepository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateCartItemQuantityHandler(ICartRepository cartRepository,
        IUnitOfWork unitOfWork)
    {
        _cartRepository = cartRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task Handle(UpdateCartItemQuantityCommand request, CancellationToken ct)
    {
        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            var cart = await _cartRepository.GetCartForModificationAsync(request.UserId, ct);
            if (cart == null)
            {
                throw new NotFoundException("Cart not found");
            }

            if (request.NewQuantity <= 0)
            {
                cart.RemoveItem(request.ProductId); // удаляем, если 0
            }
            else
            {
                cart.SetQuantity(request.ProductId, request.NewQuantity);
            }

            await _unitOfWork.SaveChangesAsync(ct);
            await _unitOfWork.CommitTransactionAsync(ct);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}
