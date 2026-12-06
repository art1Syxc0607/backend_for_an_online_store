using Application.Commands.Email;
using Application.Commands.User;
using Application.DTOs.User;
using Application.Queries.User;
using Domain.Exceptions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WebApi.Common.RateLimiting;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
//using Application.Queries.GetProfile;

namespace WebApi.Controllers;


[ApiController]
[Route("api/auth")]
public class UserController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IConfiguration _configuration;

    public UserController(IMediator mediator, IConfiguration configuration)
    {
        _mediator = mediator;
        _configuration = configuration;
    }

    [Authorize]
    [HttpGet("profile")]
    public async Task<ActionResult<UserProfileDto>> GetProfile(
    CancellationToken ct = default)
    {
        var query = new GetProfileQuery
        {
            UserId = GetCurrentUserId()
        };

        var result = await _mediator.Send(query, ct);
        return Ok(result);
    }

    [EnableRateLimiting(RateLimitPolicies.AuthRegister)]
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponseDto>> Register([FromBody] RegisterDto dto, CancellationToken ct)
    {
        // Запоминаем IP-адрес клиента
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

        var command = new RegisterCommand { 
            Email = dto.Email,
            UserName = dto.UserName,
            Password = dto.Password,
            UserIP = clientIp,

            // Публичный адрес API для ссылки в письме
            BaseUrl = $"{Request.Scheme}://{Request.Host}"
        };
        var result = await _mediator.Send(command, ct);
        return Ok(result);
    }

    // Ссылка из письма открывается в браузере без JWT, поэтому эндпоинт
    // анонимный. Секретом является одноразовый токен с ограниченным сроком.
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.EmailConfirm)]
    [HttpGet("confirm-email")]
    public async Task<IActionResult> ConfirmEmail([FromQuery] int userId, [FromQuery] string token, CancellationToken ct)
    {
        var result = await _mediator.Send(new ConfirmEmailCommand
        {
            UserId = userId,
            Token = token
        }, ct);

        var status = result switch
        {
            ConfirmEmailResult.Success => "success",
            ConfirmEmailResult.AlreadyConfirmed => "already-confirmed",
            _ => "invalid"
        };

        var frontendUrl = _configuration["App:FrontendUrl"];
        if (!string.IsNullOrWhiteSpace(frontendUrl))
            return Redirect($"{frontendUrl.TrimEnd('/')}/email-confirmed?status={status}");

        // FrontendUrl не задан (API без SPA) — отдаём простую страницу,
        // чтобы пользователь не увидел пустой ответ 204.
        return Content(BuildConfirmEmailPage(status), "text/html; charset=utf-8");
    }

    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.EmailResend)]
    [HttpGet("resend-confirmation-email")]
    public async Task<IActionResult> ResendConfirmEmail(CancellationToken ct)
    {
        try
        {
            var command = new ResendConfirmationCommand
            {
                Email = GetCurrentUserEmail(),
                BaseUrl = $"{Request.Scheme}://{Request.Host}"
            };

            await _mediator.Send(command, ct);
            return NoContent();
        }
        catch (DomainException ex) when (ex.Message.Contains("already confirmed"))
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (DomainException ex) when (ex.Message.Contains("wait 5 minutes"))
        {
            return StatusCode(429, new { error = ex.Message }); // 429 Too Many Requests
        }
        catch (NotFoundException)
        {
            return NotFound(new { error = "User not found" });
        }
    }

    [EnableRateLimiting(RateLimitPolicies.AuthLogin)]
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginDto loginDto, CancellationToken ct)
    {
        // Запоминаем IP-адрес клиента
        var userIP = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

        var command = new LoginCommand
        {
            Email = loginDto.Email,
            Password = loginDto.Password,
            UserIP = userIP,

            // Публичный адрес API для ссылок в письмах
            BaseUrl = $"{Request.Scheme}://{Request.Host}"
        };

        var result = await _mediator.Send(command, ct);

        return Ok(result);
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthRequestReset)]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto, CancellationToken ct)
    {
        var command = new ChangePasswordCommand
        {
            Email = dto.Email,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
        };

        await _mediator.Send(command, ct);

        // Всегда возвращаем 200 OK, чтобы не раскрывать существование email
        return Ok(new { Message = "If the email exists, a reset code has been sent." });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthSubmitReset)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto dto, CancellationToken ct)
    {
        var command = new ResetPasswordCommand
        {
            Email = dto.Email,
            Code = dto.Code,
            NewPassword = dto.NewPassword,
            ConfirmPassword = dto.ConfirmPassword
        };

        await _mediator.Send(command, ct);
        return Ok(new { Message = "Password successfully changed" });
    }

    private static string BuildConfirmEmailPage(string status)
    {
        var (title, message, accent) = status switch
        {
            "success" => (
                "Email подтверждён",
                "Готово! Теперь вы можете войти в аккаунт.",
                "#16a34a"),
            "already-confirmed" => (
                "Email уже подтверждён",
                "Этот адрес уже был подтверждён ранее. Можно входить.",
                "#2563eb"),
            _ => (
                "Ссылка недействительна",
                "Ссылка устарела или уже была использована. Запросите новое письмо в личном кабинете.",
                "#dc2626")
        };

        return $"""
            <!DOCTYPE html>
            <html lang="ru">
            <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>{title}</title>
            </head>
            <body style="margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;background:#f5f5f5;font-family:Arial,sans-serif;">
                <div style="max-width:420px;padding:32px;background:#fff;border-radius:12px;box-shadow:0 8px 24px rgba(0,0,0,.08);text-align:center;">
                    <h1 style="margin:0 0 12px;font-size:22px;color:{accent};">{title}</h1>
                    <p style="margin:0;color:#444;line-height:1.6;">{message}</p>
                </div>
            </body>
            </html>
            """;
    }

    private int GetCurrentUserId()
    {
        var claim = User.FindFirst("userId") ?? User.FindFirst(ClaimTypes.NameIdentifier);
        return int.Parse(claim!.Value);
    }

    private string GetCurrentUserEmail()
    {
        var claim = User.FindFirst(ClaimTypes.Email)
            ?? User.FindFirst(JwtRegisteredClaimNames.Email);

        if (claim == null)
            throw new UnauthorizedAccessException("Email claim not found in token");

        return claim.Value;
    }
}
