using Application.Common;
using Application.DTOs.Product;
using Application.Interfaces;
using MediatR;

namespace Application.Queries.Product;

public class GetAllProductsHandler(IProductRepository productRepository)
    : IRequestHandler<GetAllProductsCommand, PagedResult<ProductResponseDto>>
{
    public Task<PagedResult<ProductResponseDto>> Handle(GetAllProductsCommand command, CancellationToken ct)
        => productRepository.GetAllProductsAsync(command.PageNumber, command.PageSize, ct);
}
