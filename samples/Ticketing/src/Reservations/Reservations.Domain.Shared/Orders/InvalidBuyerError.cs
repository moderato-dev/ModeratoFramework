using Moderato.Results;

namespace Reservations.Domain.Shared.Orders;

/// <summary>The buyer's details are not valid (400 on the field).</summary>
/// <param name="Reason">What is wrong.</param>
public sealed record InvalidBuyerError(BuyerProblem Reason) : DomainError("orders.buyer-invalid");
