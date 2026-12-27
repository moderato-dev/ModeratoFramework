using Moderato.Modules.Audit.Infrastructure.Database;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Modules.Audit.Contracts.Queries;
using Moderato.Modules.Audit.Contracts.Responses;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SplittingTheAuditByPeriod(
    AuditDatabase database
) : IClassFixture<AuditDatabase>,
    IAsyncLifetime
{
    private const string PeriodStarts = """
        FROM sys.partition_range_values v
        JOIN sys.partition_functions f ON f.function_id = v.function_id
        WHERE f.name = 'AuditRecordsPerMonth' AND CAST(v.value AS datetimeoffset) > SYSUTCDATETIME()
        """;

    private AuditApp _app = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _app = await AuditApp.StartAsync(database.ConnectionString);
        await AddPeriodsAsync();
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_periods_of_the_next_year_are_made_ahead_of_time() =>
        Assert.Equal(12, await CountComingPeriodsAsync());

    [Fact]
    public async Task A_missing_period_never_stops_writing_and_is_made_again()
    {
        var afterTheLast = (await FirstComingPeriodAsync()).AddDays(3);
        await RemoveComingPeriodsAsync();
        var record = Records.Note(_app.Time, entityId: "late", occurredAt: afterTheLast);

        var delivered = await _app.DeliverAsync(record, TestTenants.Acme);
        await AddPeriodsAsync();

        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        Assert.Equal(12, await CountComingPeriodsAsync());
        Assert.Equal(["late"], await SearchAsync(new AuditRecordsQuery { EntityId = "late" }));
    }

    [Fact]
    public async Task A_search_on_a_time_range_reads_only_the_periods_of_that_range()
    {
        var start = await FirstComingPeriodAsync();
        for (var month = 0; month < 5; month++)
        {
            var record = Records.Note(
                _app.Time,
                entityId: month.ToString(CultureInfo.InvariantCulture),
                occurredAt: start.AddMonths(month).AddDays(1));
            var delivered = await _app.DeliverAsync(record, TestTenants.Acme);
            Assert.Equal(DeliveryStatus.Handled, delivered.Status);
        }

        var query = new AuditRecordsQuery
        {
            OccurredFrom = start.AddMonths(2),
            OccurredBefore = start.AddMonths(3).AddDays(-1),
        };
        // SQL Server reads every period once to make its statistics, on the first search.
        await SearchAsync(query);
        var before = await ReadsPerPeriodAsync();
        var found = await SearchAsync(query);
        var after = await ReadsPerPeriodAsync();

        var period = await database.ScalarAsync<int>(
            "SELECT $PARTITION.AuditRecordsPerMonth(@at)",
            ("@at", start.AddMonths(2)));
        Assert.Equal(["2"], found);
        Assert.Equal([period], after.Where(read => read.Value != before[read.Key]).Select(read => read.Key));
    }

    private Task AddPeriodsAsync() => _app.Services.GetRequiredService<AuditPeriods>().AddAsync(Token);

    private Task<int> CountComingPeriodsAsync() => database.ScalarAsync<int>($"SELECT COUNT(*) {PeriodStarts}");

    private Task<DateTimeOffset> FirstComingPeriodAsync() =>
        database.ScalarAsync<DateTimeOffset>($"SELECT MIN(CAST(v.value AS datetimeoffset)) {PeriodStarts}");

    private Task RemoveComingPeriodsAsync() =>
        Sql.ExecuteAsync(database.ConnectionString, $"""
            DECLARE @start datetimeoffset = (SELECT MAX(CAST(v.value AS datetimeoffset)) {PeriodStarts});
            WHILE @start IS NOT NULL
            BEGIN
                ALTER PARTITION FUNCTION AuditRecordsPerMonth() MERGE RANGE (@start);
                SET @start = (SELECT MAX(CAST(v.value AS datetimeoffset)) {PeriodStarts});
            END;
            """, Token);

    private async Task<IReadOnlyList<string?>> SearchAsync(AuditRecordsQuery query)
    {
        using var client = _app.CreateAuditor(TestTenants.Acme);
        using var response = await client.QueryAsJsonAsync(
            new Uri("/api/moderato/audit/records", UriKind.Relative),
            query,
            Token);
        return [.. (await response.ReadPageAsync<AuditRecordItem>(Token)).Items.Select(record => record.EntityId)];
    }

    private async Task<IReadOnlyDictionary<int, long>> ReadsPerPeriodAsync()
    {
        var reads = await database.ScalarAsync<string>("""
            SELECT STRING_AGG(CONCAT(period, ':', reads), ',') FROM (
                SELECT partition_number AS period, SUM(range_scan_count + singleton_lookup_count) AS reads
                FROM sys.dm_db_index_operational_stats(DB_ID(), OBJECT_ID('audit.AuditRecords'), NULL, NULL)
                GROUP BY partition_number) AS stats
            """);
        return reads.Split(',').Select(read => read.Split(':')).ToDictionary(
            read => int.Parse(read[0], CultureInfo.InvariantCulture),
            read => long.Parse(read[1], CultureInfo.InvariantCulture));
    }
}
