using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.Idempotency.EntityFrameworkCore.Tests.Fixtures;

namespace Moderato.Idempotency.EntityFrameworkCore.Tests;

/// <summary>
/// The EF Core model of the idempotency records, as documented for the module's migration (no database needed).
/// </summary>
public sealed class MappingTheIdempotencyTable : IDisposable
{
    private readonly OrdersDbContext _db = new(new DbContextOptionsBuilder<OrdersDbContext>()
        .UseSqlServer("Server=unused;Database=unused;TrustServerCertificate=True").Options);

    public void Dispose() => _db.Dispose();

    [Theory]
    [InlineData("Id", "char(64)", false)]
    [InlineData("TenantId", "uniqueidentifier", true)]
    [InlineData("UserId", "nvarchar(256)", true)]
    [InlineData("Endpoint", "nvarchar(450)", false)]
    [InlineData("IdempotencyKey", "nvarchar(255)", false)]
    [InlineData("RequestHash", "varchar(64)", false)]
    [InlineData("ExpiresAt", "datetimeoffset", false)]
    [InlineData("StatusCode", "int", true)]
    [InlineData("ResponseHeaders", "nvarchar(max)", true)]
    [InlineData("ResponseBody", "varbinary(max)", true)]
    public void Maps_the_columns(string column, string type, bool isNullable)
    {
        var found = Table().FindColumn(column);

        Assert.NotNull(found);
        Assert.Equal((type, isNullable), (found.StoreType, found.IsNullable));
    }

    [Fact]
    public void Puts_the_table_in_the_modules_schema_keyed_by_the_scoped_key_hash()
    {
        var table = Table();

        Assert.Equal(OrdersDbContext.Schema, table.Schema);
        Assert.Equal(["Id"], table.PrimaryKey!.Columns.Select(c => c.Name));
        Assert.Equal("PK_IdempotencyRecords", table.PrimaryKey.Name);
    }

    [Fact]
    public void Indexes_the_expiry_for_the_retention_job() =>
        Assert.Equal(
            ["ExpiresAt"],
            Assert.Single(Table().Indexes, index => index.Name == "IX_IdempotencyRecords_ExpiresAt").Columns.Select(
                c => c.Name));

    private ITable Table() =>
        Assert.Single(_db.Model.GetRelationalModel().Tables, table => table.Name == IdempotencyTables.TableName);
}
