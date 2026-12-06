namespace Application.DTOs.Product;

public sealed record ProductSearchResultDto(string Name, decimal Price, int AvailableQuantity);
