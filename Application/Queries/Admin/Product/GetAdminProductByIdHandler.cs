using Application.DTOs.Admin.Product;
using Application.Interfaces;
using MediatR;

namespace Application.Queries.Admin.Product;

public class GetAdminProductByIdHandler(IProductRepository productRepository)
    : IRequestHandler<GetAdminProductByIdQuery, AdminProductDto?>
{
    public Task<AdminProductDto?> Handle(GetAdminProductByIdQuery request, CancellationToken ct)
        => productRepository.GetAdminProductAsync(request.Id, ct);
}
