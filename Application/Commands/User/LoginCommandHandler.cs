using Application.DTOs.Email;
using Application.DTOs.User;
using Application.Interfaces;
using Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.User;

public class LoginCommandHandler : IRequestHandler<LoginCommand, AuthResponseDto>
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly ILogger<LoginCommandHandler> _logger;
    private readonly ICurrentRequestService _currentRequest;
    private readonly ILocationService _locationService;
    private readonly IDeviceInfoService _deviceInfoService;
    private readonly IEmailTemplateService _emailTemlateService;
    private readonly IEmailBackgroundService _emailBackgroundService; // ← Внедряем фоновый сервис!

    public LoginCommandHandler(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    IJwtService jwtService, ILogger<LoginCommandHandler> logger,
    ICurrentRequestService currentRequestService, ILocationService location,
    IDeviceInfoService deviceInfoService, 
    IEmailTemplateService emailTemplateService,
    IEmailBackgroundService emailBackgroundService)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _logger = logger;
        _currentRequest = currentRequestService;
        _locationService = location;
        _deviceInfoService = deviceInfoService;
        _emailTemlateService = emailTemplateService;
        _emailBackgroundService = emailBackgroundService;
    }

    public async Task<AuthResponseDto> Handle(LoginCommand request, CancellationToken ct)
    {
        // Логируем попытку входа
        _logger.LogInformation(
            "Login attempt: Email {Email}, IP {IP}",
            request.Email,
            request.UserIP ?? "Unknown"
        );

        var user = await _userRepository.GetByEmailAsync(request.Email, ct);

        // Пользователь не найден
        if (user == null)
        {
            _logger.LogWarning(
                "Login failed: User not found. Email {Email}, IP {IP}",
                request.Email,
                request.UserIP ?? "Unknown"
            );
            throw new UnauthorizedException("Invalid email or password.");
        }

        // Пароль неверный
        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            _logger.LogWarning(
                "Login failed: Invalid password. Email {Email}, IP {IP}, UserId {UserId}",
                request.Email,
                request.UserIP ?? "Unknown",
                user.Id
            );
            throw new UnauthorizedException("Invalid email or password.");
        }

        // Пользователь заблокирован
        if (!user.IsActive)
        {
            _logger.LogWarning(
                "Login failed: User is blocked. Email {Email}, IP {IP}, UserId {UserId}, BlockReason {BlockReason}",
                request.Email,
                request.UserIP ?? "Unknown",
                user.Id,
                user.BlockReason ?? "No reason"
            );
            throw new ForbiddenException("Your account has been blocked. Please contact support.");
        }

        var jwtToken = _jwtService.GenerateToken(user);
        var response = new AuthResponseDto
        {
            Email = request.Email,
            UserName = user.UserName,
            Token = jwtToken.Token,
            ExpiresIn = jwtToken.ExpiresAt,
            UserId = user.Id,
            IsEmailConfirmed = user.IsEmailConfirmed
        };

        _logger.LogInformation(
            "Login successful: Email {Email}, UserId {UserId}, IP {IP}",
            user.Email,
            user.Id,
            request.UserIP ?? "Unknown"
        );


        // Отправляем email уведомление
        try
        {
            var location = await _locationService
                .GetLocationByIpAsync(request.UserIP ?? string.Empty, ct);
            var emailToSend = _emailTemlateService
                .CreateLoginNotificationEmail(user, DateTime.UtcNow, request.BaseUrl,
                _deviceInfoService.GetDeviceInfo(_currentRequest.GetUserAgent()),
               location);

            // добавление в очередь фонового сервиса для отправки Email
            await _emailBackgroundService.Enqueue(
                    emailToSend
                );
            _logger.LogInformation("Login notification queued for {Email}", user.Email);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "Failed to queue login notification to {Email}", user.Email);
        }

        return response;
    }
}
