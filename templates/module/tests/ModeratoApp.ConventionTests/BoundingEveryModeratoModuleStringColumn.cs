using ModeratoModule.Infrastructure.Database;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace ModeratoApp.ConventionTests;

public sealed class BoundingEveryModeratoModuleStringColumn(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public void Every_string_column_has_a_length_or_an_explicit_column_type() =>
        SchemaAssert.EveryStringColumnHasALength<ModeratoModuleDbContext>(host.Services);
}
