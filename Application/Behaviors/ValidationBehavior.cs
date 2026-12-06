using Domain.Exceptions;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;
using DomainValidationException = Domain.Exceptions.ValidationException;

namespace Application.Behaviors;

/// <summary>
/// Pipeline behavior: валидирует команды и запросы через FluentValidation
/// ДО вызова handler'а (и до кэша, т.к. регистрируется самым внешним).
/// </summary>
public class ValidationBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;
    private readonly ILogger<ValidationBehavior<TRequest, TResponse>> _logger;

    public ValidationBehavior(
        IEnumerable<IValidator<TRequest>> validators,
        ILogger<ValidationBehavior<TRequest, TResponse>> logger)
    {
        _validators = validators;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        var errors = new List<ValidationErrorDetail>();
        foreach (var validator in _validators)
        {
            var result = await validator.ValidateAsync(request, ct);
            foreach (var failure in result.Errors)
            {
                if (failure is null)
                    continue;

                errors.Add(new ValidationErrorDetail(
                    string.IsNullOrWhiteSpace(failure.PropertyName) ? "request" : failure.PropertyName,
                    failure.ErrorMessage));
            }
        }

        if (errors.Count == 0)
            return await next();

        _logger.LogDebug(
            "Validation failed for {RequestName}: {ErrorCount} error(s)",
            typeof(TRequest).Name,
            errors.Count);

        throw new DomainValidationException(errors);
    }
}
