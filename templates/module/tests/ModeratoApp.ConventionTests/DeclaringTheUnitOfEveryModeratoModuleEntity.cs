using ModeratoModule.Infrastructure.Database;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace ModeratoApp.ConventionTests;

public sealed class DeclaringTheUnitOfEveryModeratoModuleEntity(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public void Every_entity_is_owned_by_a_unit_type_or_shared_across_units() =>
        UnitAssert.EveryEntityDeclaresItsUnit<ModeratoModuleDbContext>(host.Services);
}
