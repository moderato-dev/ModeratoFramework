using Banking.Infrastructure.Database;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Banking.ConventionTests;

// <snippet:unit-declarations>
public sealed class DeclaringTheUnitOfEveryEntity(
    BankingHost host
) : IClassFixture<BankingHost>
{
    [Fact]
    public void Every_entity_is_owned_by_a_unit_type_or_shared_across_units() =>
        UnitAssert.EveryEntityDeclaresItsUnit<BankingDbContext>(host.Services);
}
// </snippet:unit-declarations>
