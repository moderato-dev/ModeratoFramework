using Catalog.Infrastructure.Database;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Ticketing.ConventionTests;

public sealed class BoundingEveryCatalogStringColumn(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public void Every_string_column_has_a_length_or_an_explicit_column_type() =>
        SchemaAssert.EveryStringColumnHasALength<CatalogDbContext>(host.Services);
}
