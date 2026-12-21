using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>The buyer's details are not valid.</summary>
/// <param name="Reason">What is wrong.</param>
public sealed record InvalidBuyerError(BuyerProblem Reason) : InvalidError("orders.buyer-invalid");
