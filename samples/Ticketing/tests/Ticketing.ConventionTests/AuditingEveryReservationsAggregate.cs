using Moderato.EntityFrameworkCore.Auditing;
using Moderato.Testing.Architecture;
using Reservations.Domain.Orders;
using Reservations.Infrastructure.Database;

namespace Ticketing.ConventionTests;

public sealed class AuditingEveryReservationsAggregate(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public void Every_aggregate_has_an_audit_configuration() =>
        ModuleConventions.For(module => module.Domain(typeof(Order).Assembly))
            .EveryAggregateHasAuditConfiguration(
                EntityFrameworkAuditing.AuditedTypes<ReservationsDbContext>(host.Services));
}
