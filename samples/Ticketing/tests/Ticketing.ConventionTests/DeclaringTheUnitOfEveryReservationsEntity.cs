using Reservations.Infrastructure.Database;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Ticketing.ConventionTests;

public sealed class DeclaringTheUnitOfEveryReservationsEntity(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public void Every_entity_is_owned_by_a_unit_type_or_shared_across_units() =>
        UnitAssert.EveryEntityDeclaresItsUnit<ReservationsDbContext>(host.Services);
}
