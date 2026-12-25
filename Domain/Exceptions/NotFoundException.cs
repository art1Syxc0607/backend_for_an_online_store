namespace Domain.Exceptions;

public class NotFoundException : DomainException
{
    public NotFoundException(string message = "Ресурс не найден")
        : base(message, "NOT_FOUND", 404) { }

    public NotFoundException(string entityName, int id)
        : this($"{entityName} with ID {id} not found") { }
}
