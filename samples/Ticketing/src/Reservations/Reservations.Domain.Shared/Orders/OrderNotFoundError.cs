using Moderato.Results;

namespace Reservations.Domain.Shared.Orders;

/// <summary>No such order for the caller (404: another customer's or tenant's order does not exist either).</summary>
/// <param name="OrderId">The order asked for.</param>
public sealed record OrderNotFoundError(OrderId OrderId) : DomainError("orders.not-found");
