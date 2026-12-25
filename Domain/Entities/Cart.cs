using Domain.Exceptions;

namespace Domain.Entities;

public class Cart
{
    private List<CartItem> _items = new();

    public int Id { get; private set; }
    public int UserId { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    // Навигационные свойства
    public virtual User User { get; private set; } = null!;
    public virtual IReadOnlyCollection<CartItem> Items => _items.AsReadOnly();

    private Cart() { }

    public Cart(User user)
    {
        User = user ?? throw new DomainException("User cannot be null.");
        UserId = user.Id;
        Touch();
    }

    // Бизнес-методы
    public void AddItem(Product product, int quantity)
    {
        if (product == null) throw new DomainException("Product cannot be null.");
        if (quantity <= 0) throw new DomainException("Quantity must be positive.");
        if (product.StockQuantity < quantity)
            throw new DomainException($"Not enough stock. Available: {product.StockQuantity}");

        var existingItem = _items.FirstOrDefault(i => i.ProductId == product.Id);
        if (existingItem != null)
        {
            existingItem.IncreaseQuantity(quantity);
        }
        else
        {
            _items.Add(new CartItem(this, product, quantity));
        }
        Touch();
    }
    // 1. Удалить ВЕСЬ товар из корзины
    public void RemoveItem(int productId)
    {
        var item = _items.FirstOrDefault(i => i.ProductId == productId);
        if (item == null) throw new DomainException("Item not found in cart.");
        _items.Remove(item);
        Touch();
    }

    // 2. Уменьшить КОЛИЧЕСТВО товара (на 1 или на указанное число)
    public void DecreaseItemQuantity(int productId, int quantity = 1)
    {
        if (quantity <= 0)
            throw new DomainException("Quantity must be positive.");

        var item = _items.FirstOrDefault(i => i.ProductId == productId);
        if (item == null)
            throw new DomainException("Item not found in cart.");

        // Если количество становится 0 или меньше — удаляем товар полностью
        if (item.Quantity <= quantity)
        {
            _items.Remove(item);
        }
        else
        {
            item.DecreaseQuantity(quantity); // ← метод в CartItem
        }

        Touch();
    }

    // обновить количество до конкретного значения
    public void SetQuantity(int productId, int newQuantity)
    {
        if (newQuantity <= 0)
            throw new DomainException("Quantity must be positive.");

        var item = _items.FirstOrDefault(i => i.ProductId == productId);
        if (item == null)
            throw new DomainException("Item not found in cart.");

        item.SetQuantity(newQuantity);
        Touch();
    }

    public void Clear()
    {
        _items.Clear();
        Touch();
    }

    // A child change must update the cart row so EF checks its xmin.
    // PostgreSQL timestamps have microsecond precision.
    private void Touch()
    {
        var now = DateTime.UtcNow;
        UpdatedAt = now > UpdatedAt ? now : UpdatedAt.AddMicroseconds(1);
    }

    public decimal GetTotalPrice()
    {
        return _items.Sum(i => i.Product.Price * i.Quantity);
    }
}