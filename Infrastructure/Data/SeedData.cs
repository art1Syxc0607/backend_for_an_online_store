// Infrastructure/Data/SeedData.cs
using Application.Interfaces;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

public static class SeedData
{
    // Arbitrary application-wide key for the seeding advisory lock.
    private const int SeedAdvisoryLockId = 727_001;

    public static async Task InitializeAsync(AppDbContext context, IPasswordHasher passwordHasher,
        string? adminPassword, bool demoEnabled)
    {
        var isPostgres = context.Database.ProviderName?
            .Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true;

        if (!isPostgres)
        {
            await SeedAsync(context, passwordHasher, adminPassword, demoEnabled);
            return;
        }

        // A transaction-scoped advisory lock keeps two application instances
        // from seeding the same empty database concurrently (duplicated rows,
        // 23505 on unique indexes, startup crash). The lock is released
        // automatically on commit/rollback.
        await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock({0})", SeedAdvisoryLockId);

        try
        {
            await SeedAsync(context, passwordHasher, adminPassword, demoEnabled);
            await context.Database.CommitTransactionAsync();
        }
        catch
        {
            await context.Database.RollbackTransactionAsync();
            throw;
        }
    }

    private static async Task SeedAsync(AppDbContext context, IPasswordHasher passwordHasher,
        string? adminPassword, bool demoEnabled)
    {
        if (!await context.Users.AnyAsync(u => u.Email == "admin@store.com"))
        {
            if (string.IsNullOrWhiteSpace(adminPassword))
                throw new InvalidOperationException("Set ADMIN_PASSWORD to create the initial administrator.");

            var admin = CreateConfirmedUser("admin@store.com", adminPassword, "Admin", passwordHasher);
            admin.PromoteToAdmin();
            context.Users.Add(admin);
        }

        if (demoEnabled && !await context.Users.AnyAsync(u => u.Email == "demo@example.test"))
        {
            context.Users.Add(CreateConfirmedUser("demo@example.test", "DemoStore123!", "Demo", passwordHasher));
        }

        await context.SaveChangesAsync();

        if (!await context.Categories.AnyAsync())
        {
            var categories = new List<Category>
            {
                new Category("Электроника", "Смартфоны, ноутбуки, планшеты"),
                new Category("Одежда", "Мужская и женская одежда"),
                new Category("Книги", "Художественная и техническая литература"),
                new Category("Дом и сад", "Мебель, инструменты, растения")
            };

            context.Categories.AddRange(categories);
            await context.SaveChangesAsync();
        }

        // ===== 3. ПРОДУКТЫ =====
        if (!await context.Products.AnyAsync())
        {
            var categories = await context.Categories.ToListAsync();
            var electronics = categories.First(c => c.Name == "Электроника");
            var clothing = categories.First(c => c.Name == "Одежда");
            var books = categories.First(c => c.Name == "Книги");

            var products = new List<Product>
            {
                new Product("iPhone 15 Pro", 999.99m, 750.00m, 10, "Последний iPhone", electronics.Id),
                new Product("Samsung Galaxy S24", 899.99m, 650.00m, 15, "Флагман Samsung", electronics.Id),
                new Product("MacBook Pro 14\"", 1999.99m, 1400.00m, 5, "Профессиональный ноутбук", electronics.Id),
                new Product("Футболка хлопковая", 29.99m, 15.00m, 50, "Качественная футболка", clothing.Id),
                new Product("Джинсы классические", 79.99m, 40.00m, 30, "Синие джинсы", clothing.Id),
                new Product("Clean Architecture", 49.99m, 25.00m, 20, "Книга Роберта Мартина", books.Id),
                new Product("C# 12 и .NET 8", 64.99m, 35.00m, 15, "Современный C#", books.Id)
            };

            context.Products.AddRange(products);
            await context.SaveChangesAsync();
        }

        // ===== 4. ДОБАВИТЬ КОРЗИНЫ ДЛЯ ПОЛЬЗОВАТЕЛЕЙ (опционально) =====
        // ...
    }

    private static User CreateConfirmedUser(string email, string password, string name, IPasswordHasher passwordHasher)
    {
        var user = new User(email, passwordHasher.HashPassword(password), name);
        var token = Guid.NewGuid().ToString("N");
        user.GenerateEmailConfirmationToken(token, DateTime.UtcNow.AddMinutes(5));
        user.ConfirmEmail(token);
        return user;
    }
}
