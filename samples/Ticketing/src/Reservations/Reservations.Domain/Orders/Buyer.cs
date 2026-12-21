using Moderato.Contracts;
using Moderato.Results;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Domain.Orders;

public sealed record Buyer
{
    private Buyer(string email, string name)
    {
        Email = email;
        Name = name;
    }

    public string Email { get; }

    public string Name { get; }

    public static Result<Buyer, OrderErrors.InvalidBuyer> Create(string? email, string? name)
    {
        var trimmedEmail = email?.Trim() ?? string.Empty;
        var at = trimmedEmail.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0 || at != trimmedEmail.LastIndexOf(
            '@',
            StringComparison.Ordinal) || at == trimmedEmail.Length - 1 || trimmedEmail.Length > StringLengths.Email)
            return new OrderErrors.InvalidBuyer(BuyerProblem.EmailInvalid);

        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length == 0)
            return new OrderErrors.InvalidBuyer(BuyerProblem.NameEmpty);

        if (trimmedName.Length > StringLengths.Name)
            return new OrderErrors.InvalidBuyer(BuyerProblem.NameTooLong);

        return new Buyer(trimmedEmail, trimmedName);
    }

    public static Buyer FromStorage(string email, string name) => new(email, name);
}
