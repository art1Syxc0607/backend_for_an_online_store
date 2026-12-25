using Application.DTOs.Product;
using Application.Interfaces;
using Domain.Exceptions;
using MediatR;

namespace Application.Queries.Product;

public class GetProductHandler(IProductRepository productRepository)
    : IRequestHandler<GetProductQuery, ProductResponseDto>
{
    public async Task<ProductResponseDto> Handle(GetProductQuery request, CancellationToken ct)
        => await productRepository.GetCatalogProductAsync(request.Id, ct)
            ?? throw new NotFoundException($"Product with ID {request.Id} not found");
}
