// WebAPITests/Integration/Email/ConfirmEmailTests.cs
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebAPITests.Infrastructure;

public class ConfirmEmailTests : IntegrationTestBase
{
    private const string FrontendUrl = "http://localhost:5173";

    public ConfirmEmailTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task ConfirmEmail_WhenLinkOpenedWithoutJwt_ConfirmsEmailAndRedirects()
    {
        // Arrange
        var email = "confirm-email-ok@mail.com";
        var (userId, token) = await RegisterAndGetTokenAsync(email);
        var client = CreateNonRedirectingClient();

        // Act — браузер открывает ссылку из письма без Authorization
        var response = await client.GetAsync(
            $"/api/auth/confirm-email?userId={userId}&token={Uri.EscapeDataString(token)}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Found,
            "ссылка из письма должна работать без JWT и вести на страницу фронтенда");
        response.Headers.Location!.ToString()
            .Should().Be($"{FrontendUrl}/email-confirmed?status=success");

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Email == email);
        user.IsEmailConfirmed.Should().BeTrue();
        user.EmailConfirmationToken.Should().BeNull("токен одноразовый");
    }

    [Fact]
    public async Task ConfirmEmail_WhenLinkOpenedTwice_RedirectsWithAlreadyConfirmed()
    {
        // Arrange
        var email = "confirm-email-twice@mail.com";
        var (userId, token) = await RegisterAndGetTokenAsync(email);
        var client = CreateNonRedirectingClient();
        var url = $"/api/auth/confirm-email?userId={userId}&token={Uri.EscapeDataString(token)}";

        // Act
        var first = await client.GetAsync(url);
        var second = await client.GetAsync(url);

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.Found);
        second.StatusCode.Should().Be(HttpStatusCode.Found);
        second.Headers.Location!.ToString()
            .Should().Be($"{FrontendUrl}/email-confirmed?status=already-confirmed",
                "повторный клик не должен выглядеть как ошибка");
    }

    [Fact]
    public async Task ConfirmEmail_WithInvalidToken_RedirectsWithInvalidStatus()
    {
        // Arrange
        var email = "confirm-email-invalid@mail.com";
        var (userId, _) = await RegisterAndGetTokenAsync(email);
        var client = CreateNonRedirectingClient();

        // Act
        var response = await client.GetAsync(
            $"/api/auth/confirm-email?userId={userId}&token=not-a-real-token");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Found);
        response.Headers.Location!.ToString()
            .Should().Be($"{FrontendUrl}/email-confirmed?status=invalid");

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Email == email);
        user.IsEmailConfirmed.Should().BeFalse();
    }

    private HttpClient CreateNonRedirectingClient() =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

    private async Task<(int UserId, string Token)> RegisterAndGetTokenAsync(string email)
    {
        var response = await Client.PostAsJsonAsync("/api/auth/register", new
        {
            Email = email,
            Password = "Test123!@#",
            UserName = "ConfirmUser"
        });
        response.EnsureSuccessStatusCode();

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Email == email);

        var token = user.EmailConfirmationToken
            ?? throw new InvalidOperationException($"User {email} has no confirmation token.");

        return (user.Id, token);
    }
}
