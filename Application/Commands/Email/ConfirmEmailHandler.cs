using Application.Interfaces;
using Domain.Exceptions;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.Email;

public class ConfirmEmailHandler : IRequestHandler<ConfirmEmailCommand, ConfirmEmailResult>
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ConfirmEmailHandler(IUserRepository userRepository, IUnitOfWork unitOfWork)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<ConfirmEmailResult> Handle(ConfirmEmailCommand command, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(command.UserId, ct);
        if (user == null)
            return ConfirmEmailResult.InvalidToken;

        // Повторный клик по ссылке не должен выглядеть как ошибка.
        if (user.IsEmailConfirmed)
            return ConfirmEmailResult.AlreadyConfirmed;

        try
        {
            user.ConfirmEmail(command.Token);
        }
        catch (DomainException)
        {
            // Неверный или просроченный токен. Наружу отдаём один статус,
            // чтобы не подсказывать, какая именно проверка не прошла.
            return ConfirmEmailResult.InvalidToken;
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return ConfirmEmailResult.Success;
    }
}
