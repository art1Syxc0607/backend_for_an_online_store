using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Services;
using InfrastructureTests.Common;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace InfrastructureTests.Data;

public class SeedAccountTests
{
    [Fact]
    public async Task Initial_admin_requires_a_password_and_demo_accounts_are_opt_in()
    {
        using var fixture = new TestDatabaseFixture();
        var db = fixture.Context;
        var hasher = new PasswordHasher();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SeedData.InitializeAsync(db, hasher, null, demoEnabled: false));
        Assert.False(await db.Users.AnyAsync());

        await SeedData.InitializeAsync(db, hasher, "PrivateTestAdmin!", demoEnabled: false);
        var admin = await db.Users.SingleAsync();
        Assert.Equal(UserRole.Admin, admin.Role);
        Assert.True(admin.IsEmailConfirmed);
        Assert.True(hasher.VerifyPassword("PrivateTestAdmin!", admin.PasswordHash));

        await SeedData.InitializeAsync(db, hasher, null, demoEnabled: true);
        db.ChangeTracker.Clear();
        var demo = await db.Users.Include(u => u.Cart).SingleAsync(u => u.Email == "demo@example.test");
        Assert.Equal(UserRole.User, demo.Role);
        Assert.True(demo.IsEmailConfirmed);
        Assert.NotNull(demo.Cart);
        Assert.True(hasher.VerifyPassword("DemoStore123!", demo.PasswordHash));

        await SeedData.InitializeAsync(db, hasher, "DifferentPassword!", demoEnabled: true);
        await SeedData.InitializeAsync(db, hasher, null, demoEnabled: false);
        db.ChangeTracker.Clear();
        Assert.Equal(2, await db.Users.CountAsync());
        Assert.Equal(demo.PasswordHash, (await db.Users.SingleAsync(u => u.Id == demo.Id)).PasswordHash);
        Assert.Equal(admin.PasswordHash, (await db.Users.SingleAsync(u => u.Id == admin.Id)).PasswordHash);
    }
}
