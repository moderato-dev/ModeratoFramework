using Moderato.Results;
using Reservations.Application.Contracts.Orders;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Payments.IntegrationTests.Fixtures;

public sealed class ScriptedPayableOrders : IPayableOrders
{
    private readonly Dictionary<OrderId, PayableOrder> _orders = [];
    private readonly Lock _lock = new();

    public void Add(PayableOrder order)
    {
        lock (_lock)
            _orders[order.OrderId] = order;
    }

    public Task<Result<PayableOrder, OrderErrors.NotFound>> GetAsync(
        OrderId orderId,
        CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<Result<PayableOrder, OrderErrors.NotFound>>(
                _orders.TryGetValue(orderId, out var order) ? order : new OrderErrors.NotFound(orderId));
        }
    }
}
