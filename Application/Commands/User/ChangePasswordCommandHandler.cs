using Application.Interfaces;
using Domain.Entities;
using Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Commands.User;

public class ChangePasswordHandler : IRequestHandler<ChangePasswordCommand, Unit>
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordResetRepository _resetRepository;
    private readonly IPasswordResetService _resetService;
    private readonly IEmailBackgroundService _emailBackgroundService;
    private readonly IEmailTemplateService _emailTemplateService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<ChangePasswordHandler> _logger;

    public ChangePasswordHandler(
        IUserRepository userRepository,
        IPasswordResetRepository resetRepository,
        IPasswordResetService resetService,
        IEmailBackgroundService emailService,
        IEmailTemplateService emailTemplateService,
        IUnitOfWork unitOfWork,
        ILogger<ChangePasswordHandler> logger)
    {
        _userRepository = userRepository;
        _resetRepository = resetRepository;
        _resetService = resetService;
        _emailBackgroundService = emailService;
        _emailTemplateService = emailTemplateService;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Unit> Handle(ChangePasswordCommand command, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailAsync(command.Email, ct);

        // ✅ ВАЖНО: не раскрываем, существует ли пользователь!
        // Всегда возвращаем успех, даже если email не найден
        if (user == null)
        {
            _logger.LogWarning("Password reset requested for non-existent email: {Email}", command.Email);
            return Unit.Value;
        }

        string code;
        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            await _userRepository.LockPasswordResetAsync(user.Id, ct);
            var recent = await _resetRepository.GetLatestByUserIdAsync(user.Id, ct);
            if (recent != null && recent.CreatedAt > DateTime.UtcNow.AddSeconds(-60))
            {
                // Keep the response identical for known and unknown addresses.
                await _unitOfWork.CommitTransactionAsync(ct);
                return Unit.Value;
            }

            await _resetRepository.InvalidateUnusedAsync(user.Id, ct);
            code = _resetService.GenerateCode();
            var resetCode = new PasswordResetCode(user.Id, _resetService.HashCode(code), command.IpAddress);
            await _resetRepository.AddAsync(resetCode, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            await _unitOfWork.CommitTransactionAsync(ct);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }

        // Отправляем email уведомление
        try
        {
            var emailToSend = _emailTemplateService.CreatePasswordResetEmail(user, code);
            await _emailBackgroundService.Enqueue(emailToSend);
            _logger.LogInformation("Password reset code sent to {Email}", user.Email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send reset email code to {Email}", user.Email);
        }

        return Unit.Value;
    }
}

