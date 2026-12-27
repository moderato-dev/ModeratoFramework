using Moderato.Contracts;
using Moderato.Results;
using Reservations.Application.Contracts.Orders.Queries;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Payments.IntegrationTests.Fixtures;

public sealed class ScriptedPayableOrders
    : IQueryHandler<GetPayableOrderQuery, Result<PayableOrder, OrderErrors.NotFound>>
{
    private readonly Dictionary<OrderId, PayableOrder> _orders = [];
    private readonly Lock _lock = new();

    public void Add(PayableOrder order)
    {
        lock (_lock)
            _orders[order.OrderId] = order;
    }

    public Task<Result<PayableOrder, OrderErrors.NotFound>> HandleAsync(
        GetPayableOrderQuery query,
        CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<Result<PayableOrder, OrderErrors.NotFound>>(
                _orders.TryGetValue(query.OrderId, out var order) ? order : new OrderErrors.NotFound(query.OrderId));
        }
    }
}
