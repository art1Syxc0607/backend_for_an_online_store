using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.Email;

/// <summary>
/// Результат подтверждения email. Наружу отдаём разные статусы только для
/// удобства UX (успех / уже подтверждён / ссылка недействительна); причина
/// отказа (неверный токен или истёк срок) намеренно не раскрывается.
/// </summary>
public enum ConfirmEmailResult
{
    Success,
    AlreadyConfirmed,
    InvalidToken
}

public class ConfirmEmailCommand : IRequest<ConfirmEmailResult>
{
    public int UserId { get; init; }
    public string Token { get; init; } = string.Empty;
}
