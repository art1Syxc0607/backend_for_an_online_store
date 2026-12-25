using Application.DTOs.Email;
using Application.Interfaces;
using Domain.Exceptions;
using MediatR;
using Domain.Entities;
using Microsoft.Extensions.Logging;


namespace Application.Commands.Email;

public class ResendConfirmationHandler : IRequestHandler<ResendConfirmationCommand>
{
    private readonly IUserRepository _userRepository;
    private readonly IEmailTemplateService _emailTemplateService;
    private readonly IEmailBackgroundService _emailBackgroundService;
    private readonly ITokenGenerator _tokenGenerator;
    private readonly ILogger<ResendConfirmationHandler> _logger;
    private readonly IUnitOfWork _unitOfWork;

    public ResendConfirmationHandler(
        IUserRepository userRepository,
        IEmailTemplateService emailTemplateService,
        IEmailBackgroundService emailBackgroundService,
        ITokenGenerator tokenGenerator,
        ILogger<ResendConfirmationHandler> logger,
        IUnitOfWork unitOfWork)
    {
        _userRepository = userRepository;
        _emailTemplateService = emailTemplateService;
        _emailBackgroundService = emailBackgroundService;
        _tokenGenerator = tokenGenerator;
        _logger = logger;
        _unitOfWork = unitOfWork;
    }

    public async Task Handle(ResendConfirmationCommand command, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailAsync(command.Email, ct);
        if (user == null)
            throw new NotFoundException("User not found");

        if (user.IsEmailConfirmed)
            throw new DomainException("Email already confirmed");

        // Проверка на спам (не чаще 1 раза в 5 минут)
        if (!user.CanResendConfirmationEmail())
            throw new DomainException("Please wait 5 minutes before requesting again", "RATE_LIMITED", 429);

        // Генерируем новый токен
        var token = _tokenGenerator.GenerateEmailConfirmationToken();
        var expiry = DateTime.UtcNow.AddHours(24);
        user.GenerateEmailConfirmationToken(token, expiry);

        await _unitOfWork.SaveChangesAsync(ct);

        // ✅ Отправляем email в фоне
        try
        {
            var email = _emailTemplateService.ResendEmailConfirmation(
                user,
                token,
                command.BaseUrl
            );

            await _emailBackgroundService.Enqueue(email);

            _logger.LogInformation(
                "Resend confirmation email queued for {Email}", user.Email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to queue resend confirmation email for {Email}", user.Email);
        }

        _logger.LogInformation(
            "Confirmation email resent to {Email}, UserId {UserId}",
            user.Email,
            user.Id
        );
    }
}
