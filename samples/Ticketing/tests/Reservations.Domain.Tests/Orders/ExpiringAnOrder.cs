using Moderato.Testing;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Tests.Orders;

public sealed class ExpiringAnOrder
{
    [Theory]
    [InlineData(OrderState.Pending)]
    [InlineData(OrderState.AwaitingPayment)]
    public void An_unpaid_order_expires_when_its_hold_lapses_and_raises_OrderExpired(OrderState state)
    {
        var clock = Stored.Clock();
        var order = Stored.InState(state);
        clock.Advance(TimeSpan.FromMinutes(15));

        Assert.True(order.Expire(clock));

        Assert.Equal(OrderState.Expired, order.State);
        Assert.Equal(Stored.Now.AddMinutes(15), order.AssertRaised<OrderExpired>().ExpiredAt);
    }

    [Fact]
    public void Before_the_hold_lapses_nothing_expires()
    {
        var clock = Stored.Clock();
        clock.Advance(TimeSpan.FromMinutes(14));
        var order = Stored.Pending();

        Assert.False(order.Expire(clock));
        Assert.Equal(OrderState.Pending, order.State);
    }

    [Theory]
    [InlineData(OrderState.Paid)]
    [InlineData(OrderState.Cancelled)]
    [InlineData(OrderState.Expired)]
    public void A_paid_or_final_order_does_not_expire_so_the_job_may_run_twice(OrderState state)
    {
        var clock = Stored.Clock();
        clock.Advance(TimeSpan.FromHours(1));
        var order = Stored.InState(state);

        Assert.False(order.Expire(clock));
        order.AssertNoEventsRaised();
    }
}
