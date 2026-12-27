using Moderato.Modules.Audit.Infrastructure.Database;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Modules.Audit.Contracts.Queries;
using Moderato.Modules.Audit.Contracts.Responses;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests;

// The app runs as a deployed app does: an identity with data rights only (db_datareader, db_datawriter).
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class KeepingTheAuditAppendOnly(
    AuditDatabase database
) : IClassFixture<AuditDatabase>,
    IAsyncLifetime
{
    private const int PermissionDenied = 229;

    private readonly string _login = $"audit-test-{Guid.NewGuid():N}";

    private AuditApp _app = null!;
    private string _connectionString = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var password = $"aA1!{Convert.ToHexString(RandomNumberGenerator.GetBytes(16))}";
        await Sql.ExecuteAsync(database.ConnectionString, $"""
            CREATE LOGIN [{_login}] WITH PASSWORD = '{password}';
            CREATE USER [{_login}] FOR LOGIN [{_login}];
            ALTER ROLE db_datareader ADD MEMBER [{_login}];
            ALTER ROLE db_datawriter ADD MEMBER [{_login}];
            """, Token);
        _connectionString = new SqlConnectionStringBuilder(database.ConnectionString)
        {
            IntegratedSecurity = false,
            UserID = _login,
            Password = password,
            Pooling = false,
        }.ConnectionString;
        _app = await AuditApp.StartAsync(_connectionString);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        await Sql.ExecuteAsync(
            database.ConnectionString,
            $"DROP USER [{_login}]; DROP LOGIN [{_login}];",
            CancellationToken.None);
    }

    [Fact]
    public async Task The_app_stores_and_searches_records_and_adds_periods()
    {
        var delivered = await _app.DeliverAsync(Records.Note(_app.Time, entityId: "own"), TestTenants.Acme);
        await _app.Services.GetRequiredService<AuditPeriods>().AddAsync(Token);

        using var client = _app.CreateAuditor(TestTenants.Acme);
        using var response = await client.QueryAsJsonAsync(
            new Uri("/api/moderato/audit/records", UriKind.Relative),
            new AuditRecordsQuery { EntityId = "own" },
            Token);
        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        Assert.Single((await response.ReadPageAsync<AuditRecordItem>(Token)).Items);
    }

    [Theory]
    [InlineData("UPDATE audit.AuditRecords SET UserId = 'somebody-else'")]
    [InlineData("DELETE FROM audit.AuditRecords")]
    public async Task The_database_refuses_a_change_or_a_removal(string statement)
    {
        var refused = await Assert.ThrowsAsync<SqlException>(
            () => Sql.ExecuteAsync(_connectionString, statement, Token));

        Assert.Equal(PermissionDenied, refused.Number);
    }

    [Theory]
    [InlineData("TRUNCATE TABLE audit.AuditRecords")]
    [InlineData("ALTER PARTITION FUNCTION AuditRecordsPerMonth() MERGE RANGE ('2020-01-01')")]
    [InlineData("GRANT DELETE ON audit.AuditRecords TO public")]
    public async Task The_app_cannot_get_around_it(string statement) =>
        await Assert.ThrowsAsync<SqlException>(() => Sql.ExecuteAsync(_connectionString, statement, Token));
}
