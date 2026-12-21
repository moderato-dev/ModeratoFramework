using Moderato.Contracts;
using Moderato.Results;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Domain.Orders;

/// <summary>Who pays: email and name (personal data: excluded from the audit, never logged).</summary>
public sealed record Buyer
{
    private Buyer(string email, string name)
    {
        Email = email;
        Name = name;
    }

    /// <summary>The email address.</summary>
    public string Email { get; }

    /// <summary>The name.</summary>
    public string Name { get; }

    /// <summary>
    /// A buyer from what the customer typed: trimmed; an email with one <c>@</c> and text on both sides; a name.
    /// </summary>
    /// <param name="email">The email.</param>
    /// <param name="name">The name.</param>
    /// <returns>The buyer, or what is wrong.</returns>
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

    /// <summary>A stored buyer, without checks.</summary>
    /// <param name="email">The email.</param>
    /// <param name="name">The name.</param>
    /// <returns>The buyer.</returns>
    public static Buyer FromStorage(string email, string name) => new(email, name);
}
