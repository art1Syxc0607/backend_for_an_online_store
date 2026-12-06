using Application.Common;
using Application.DTOs.Product;
using Application.Interfaces;
using MediatR;

namespace Application.Queries.Product;

public class GetProductsFilterCommandHandler(IProductRepository productRepository)
    : IRequestHandler<GetProductsFilterCommand, PagedResult<ProductResponseDto>>
{
    public Task<PagedResult<ProductResponseDto>> Handle(GetProductsFilterCommand command, CancellationToken ct)
        => productRepository.GetProductsFilter(command, ct);
}
