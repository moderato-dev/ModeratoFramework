namespace Reservations.Domain.Shared.Orders;

/// <summary>What is wrong with the buyer's details.</summary>
public enum BuyerProblem
{
    /// <summary>The email address is not valid.</summary>
    EmailInvalid,

    /// <summary>The name is empty.</summary>
    NameEmpty,

    /// <summary>The name is too long.</summary>
    NameTooLong,
}
