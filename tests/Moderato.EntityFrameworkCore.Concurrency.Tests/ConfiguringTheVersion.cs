using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.EntityFrameworkCore.Concurrency.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests;

/// <summary><c>HasVersion(r => r.Version)</c> on the root row; the model is built without a database.</summary>
public sealed class ConfiguringTheVersion : IDisposable
{
    private readonly CrmDbContext _db = CrmDbContext.Create();

    public void Dispose() => _db.Dispose();

    private IProperty Version =>
        _db.Model.FindEntityType(typeof(CustomerRow))!.FindProperty(nameof(CustomerRow.Version))!;

    [Fact]
    public void Makes_the_version_a_concurrency_token() => Assert.True(Version.IsConcurrencyToken);

    [Fact]
    public void Stores_the_version_as_a_bigint() => Assert.Equal("bigint", Version.GetColumnType());

    [Fact]
    public void Leaves_the_version_to_the_save_not_the_database() =>
        Assert.Equal(ValueGenerated.Never, Version.ValueGenerated);

    [Fact]
    public async Task Refuses_to_save_a_row_the_context_does_not_track()
    {
        var row = new CustomerRow { Name = "Ada" };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _db.SaveAggregateAsync(row, new Customer("Ada"), TestContext.Current.CancellationToken));

        Assert.Contains("not tracked", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refuses_to_save_a_row_without_a_version()
    {
        var row = new AddressRow { Line = "Main Street 1" };
        _db.Add(row);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _db.SaveAggregateAsync(row, new Customer("Ada"), TestContext.Current.CancellationToken));

        Assert.Contains("HasVersion", error.Message, StringComparison.Ordinal);
    }
}
