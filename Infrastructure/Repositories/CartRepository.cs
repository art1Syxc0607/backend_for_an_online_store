using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories;

public class CartRepository : ICartRepository
{
    private readonly AppDbContext _context;

    public CartRepository(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Read-only cart projection used by <c>GetCartQueryHandler</c>.
    /// The returned entity is not tracked: changes made to it will not be saved.
    /// Use <see cref="GetCartForModificationAsync"/> for mutations.
    /// </summary>
    public async Task<Cart?> GetByUserIdAsync(int userId, CancellationToken ct = default)
    {
        return await _context.Carts
            .AsNoTracking()
            .Include(c => c.Items)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(c => c.UserId == userId, ct);
    }

    public async Task<Cart?> GetByUserIdForCheckoutAsync(int userId, CancellationToken ct = default)
    {
        // Lock only the cart row. Items are loaded without products: products are
        // locked separately in a deterministic order by the product repository.
        var cart = await _context.Carts
            .FromSqlInterpolated(
                $@"SELECT *, xmin FROM ""Carts"" WHERE ""UserId"" = {userId} FOR UPDATE")
            .FirstOrDefaultAsync(ct);

        if (cart == null)
            return null;

        // A competing SaveChanges can write CartItems before checking the
        // parent xmin. Waiting on those rows while holding the parent would
        // form a cycle. Fail checkout with 409 if an item is already being edited.
        // Tracking fixes up cart.Items from this fresh, second statement.
        await _context.CartItems
            .FromSqlInterpolated($"""
                SELECT * FROM "CartItems" WHERE "CartId" = {cart.Id}
                ORDER BY "Id" FOR UPDATE NOWAIT
                """)
            .LoadAsync(ct);

        return cart;
    }

    public Task<Cart?> GetCartForModificationAsync(int userId, CancellationToken ct = default)
    {
        // Read items and the cart version from the same PostgreSQL snapshot.
        return _context.Carts
            .AsSingleQuery()
            .Include(c => c.Items)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(c => c.UserId == userId, ct);
    }
}
