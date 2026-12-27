using System.Reflection;
using Moderato.Contracts;

namespace Ticketing.ConventionTests;

public sealed class KeepingTheWireNamesOfEvents
{
    [Fact]
    public void Every_event_keeps_its_published_name_when_its_type_moves()
    {
        string[] published =
        [
            "catalog.performance-cancelled.v1",
            "catalog.performance-completed.v1",
            "catalog.performance-put-on-sale.v1",
            "payments.payment-failed.v1",
            "payments.payment-refunded.v1",
            "payments.payment-started.v1",
            "payments.payment-succeeded.v1",
            "payments.refund-requested.v1",
            "reservations.discount-code-used.v1",
            "reservations.order-cancelled.v1",
            "reservations.order-checkout-requested.v1",
            "reservations.order-expired.v1",
            "reservations.order-paid.v1",
            "reservations.order-payment-rejected.v1",
            "reservations.order-placed.v1",
        ];

        Assert.Equal(published, NamesIn(
            "Catalog.Application.Contracts",
            "Payments.Application.Contracts",
            "Reservations.Application.Contracts"));
    }

    private static string[] NamesIn(params string[] contracts) =>
    [
        .. contracts
            .SelectMany(contract => Assembly.Load(contract).GetTypes())
            .Where(type => typeof(IIntegrationEvent).IsAssignableFrom(type) && !type.IsInterface)
            .Select(type => (string)type.GetProperty("MessageType")!.GetValue(null)!)
            .Order(StringComparer.Ordinal),
    ];
}
