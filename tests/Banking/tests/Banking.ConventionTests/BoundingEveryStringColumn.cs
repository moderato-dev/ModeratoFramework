using Banking.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;

namespace Banking.ConventionTests;

/// <summary>
/// A string column without a length would be <c>nvarchar(max)</c>: the DbContext gives every string
/// <see cref="StringLengths.Default"/>, a mapping overrides it, and only an explicit column type stays unbounded.
/// </summary>
public sealed class BoundingEveryStringColumn(
    BankingHost host
) : IClassFixture<BankingHost>
{
    [Fact]
    public void Every_string_column_has_a_length_or_an_explicit_column_type()
    {
        using var scope = host.Services.CreateScope();
        var model = scope.ServiceProvider.GetRequiredService<BankingDbContext>().Model;

        var unbounded = model.GetEntityTypes()
            .SelectMany(entity => entity.GetProperties())
            .Where(
                property => property.ClrType == typeof(string) && property.GetMaxLength() is null
                    && property.GetColumnType() is null)
            .Select(property => $"{property.DeclaringType.DisplayName()}.{property.Name}");

        Assert.Empty(unbounded);
    }
}
