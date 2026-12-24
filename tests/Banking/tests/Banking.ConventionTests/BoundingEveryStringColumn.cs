using Banking.Infrastructure.Database;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Banking.ConventionTests;

// <snippet:string-column-lengths>
public sealed class BoundingEveryStringColumn(
    BankingHost host
) : IClassFixture<BankingHost>
{
    [Fact]
    public void Every_string_column_has_a_length_or_an_explicit_column_type() =>
        SchemaAssert.EveryStringColumnHasALength<BankingDbContext>(host.Services);
}
// </snippet:string-column-lengths>
