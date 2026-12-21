using System.Globalization;
using System.Net;
using Moderato.Modules.Audit.Contracts;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests;

/// <summary>
/// ADR-0004 end to end: a module saves a change → the record enters its outbox in the same transaction → the relay
/// (host scope) → the in-process transport → the audit module stores it in the tenant of the message → <c>QUERY
/// /api/moderato/audit/records</c>.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AuditingAModuleEndToEnd(
    AuditDatabase database
) : IClassFixture<AuditDatabase>
{
    private static readonly Uri AuditRecords = new("/api/moderato/audit/records", UriKind.Relative);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_change_in_a_module_is_found_by_its_tenant_only()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        var noteId = await app.WriteNoteAsync("acme", "user-42", "Hello");

        await app.RelayAsync();

        var acme = await SearchNoteAsync(app, "acme", noteId);
        var record = Assert.Single(acme.Items);
        Assert.Equal(
            ("notes", "note", "created", "user-42"),
            (record.Module, record.EntityType, record.Action, record.UserId));
        Assert.Contains(record.Changes, change => change is { Field: "text", NewValue.Value: "Hello" });
        Assert.Empty((await SearchNoteAsync(app, "globex", noteId)).Items);
    }

    [Fact]
    public async Task A_record_delivered_twice_is_stored_once()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString, isDeliveredTwice: true);
        var noteId = await app.WriteNoteAsync("acme", "user-42", "Twice");

        await app.RelayAsync();

        Assert.Single((await SearchNoteAsync(app, "acme", noteId)).Items);
        Assert.Equal(1, await database.ScalarAsync<int>(
            "SELECT COUNT(*) FROM audit.AuditRecords WHERE Module = 'notes' AND EntityId = @id",
            ("@id", noteId.ToString(CultureInfo.InvariantCulture))));
    }

    private static async Task<Moderato.Contracts.PagedResult<AuditRecordItem>> SearchNoteAsync(
        AuditApp app,
        string tenantId,
        long noteId)
    {
        using var client = app.CreateAuditor(tenantId);
        var query = new AuditRecordsQuery
        {
            Module = "notes",
            EntityType = "note",
            EntityId = noteId.ToString(CultureInfo.InvariantCulture)
        };
        using var response = await client.QueryAsJsonAsync(AuditRecords, query, Token);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.ReadPageAsync<AuditRecordItem>(Token);
    }
}
