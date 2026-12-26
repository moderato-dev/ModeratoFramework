using Reservations.Application.Contracts.Orders;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Auditing;
using Moderato.Auditing;

namespace Ticketing.ConventionTests;

public sealed class AuditingEveryReservationsRead(
    AppHost host
) : IClassFixture<AppHost>
{
    private static readonly Dictionary<Type, (string Module, string Entity)> EntityTypes = new()
    {
        [typeof(OrderResponse)] = (Reservations.Domain.Shared.ReservationsNames.Module, "order"),
    };

    [Fact]
    public void Every_endpoint_that_returns_a_read_audited_entity_is_mapped_with_AuditedRead() =>
        Assert.Empty(AuditedReadConvention.FindUnaudited(
            host.Services.GetRequiredService<EndpointDataSource>().Endpoints,
            host.Services.GetRequiredService<IAuditPolicy>(),
            EntityTypes));
}
