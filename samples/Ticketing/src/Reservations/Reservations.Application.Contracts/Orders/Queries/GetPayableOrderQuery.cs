using Moderato.Contracts;
using Moderato.Results;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Contracts.Orders.Queries;

/// <summary>What there is to pay for an order. Another tenant's order is not found.</summary>
/// <param name="OrderId">The order.</param>
public sealed record GetPayableOrderQuery(OrderId OrderId) : IQuery<Result<PayableOrder, OrderErrors.NotFound>>;
