using Application.Common;
using Application.DTOs.Admin.Product;
using Application.Interfaces;
using MediatR;

namespace Application.Queries.Admin.Product;

public class GetAdminProductsHandler(IProductRepository productRepository)
    : IRequestHandler<GetAdminProductsQuery, PagedResult<AdminProductDto>>
{
    public Task<PagedResult<AdminProductDto>> Handle(GetAdminProductsQuery request, CancellationToken ct)
        => productRepository.GetAdminProductsAsync(request, ct);
}
