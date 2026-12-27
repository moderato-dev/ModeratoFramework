using System.Net;
using Moderato.Auditing.Primitives;
using Moderato.Modules.Audit.Contracts.Queries;
using Moderato.Modules.Audit.Contracts.Responses;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RecordingTheOrigin(
    AuditDatabase database
) : IClassFixture<AuditDatabase>
{
    private static readonly Uri AuditRecords = new("/api/moderato/audit/records", UriKind.Relative);
    private static readonly Guid UnitId = Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_change_over_HTTP_and_the_message_after_it_record_who_called_for_whom_and_from_where()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        await WriteAsync(app, "client_id=assistant,acting_for=user-7");

        var page = await SearchAsync(
            app,
            new AuditRecordsQuery
            {
                Application = "assistant",
                Channel = "api",
                UnitId = UnitId,
                ActingForUserId = "user-7"
            });

        Assert.Equal(["Copy of assistant note", "assistant note"], page.Select(TextOf));
        Assert.All(page, record =>
        {
            Assert.Equal(
                ("assistant", "api", (Guid?)UnitId, "user-7"),
                (record.Application, record.Channel, record.UnitId, record.ActingForUserId));
            Assert.Equal(
                new Dictionary<string, AuditWireValue> { ["aiModel"] = new("text", "large") },
                record.Extensions);
        });
    }

    [Fact]
    public async Task A_change_in_a_session_and_the_message_after_it_link_to_that_session()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        await WriteAsync(app, "sid=session-1");

        var page = await SearchAsync(app, new AuditRecordsQuery { SessionId = "session-1" });

        Assert.Equal(2, page.Count);
        Assert.All(page, record => Assert.Equal(("web", "session-1"), (record.Channel, record.SessionId)));
    }

    [Fact]
    public async Task The_message_after_a_change_shows_its_system_actor_triggered_by_the_user()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        await WriteAsync(app, "sid=session-3");
        const string actor = "system:handler:notes.notes.note-written.v1";

        var page = await SearchAsync(app, new AuditRecordsQuery { SessionId = "session-3" });

        Assert.Equal(
            [
                ("Copy of assistant note", null, actor, "user-42"),
                ("assistant note", "user-42", null, null)
            ],
            page.Select(record => (TextOf(record), record.UserId, record.SystemActor, record.TriggeredByUserId)));
        Assert.Equal(
            ["Copy of assistant note"],
            (await SearchAsync(app, new AuditRecordsQuery { SessionId = "session-3", SystemActor = actor }))
                .Select(TextOf));
        Assert.Equal(
            ["Copy of assistant note"],
            (await SearchAsync(
                app,
                new AuditRecordsQuery { SessionId = "session-3", TriggeredByUserId = "user-42" })).Select(TextOf));
    }

    [Theory]
    [InlineData("""{ "application": "other" }""")]
    [InlineData("""{ "channel": "mobile" }""")]
    [InlineData("""{ "unitId": "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d49" }""")]
    [InlineData("""{ "actingForUserId": "user-8" }""")]
    [InlineData("""{ "sessionId": "session-2" }""")]
    [InlineData("""{ "systemActor": "system:migrator" }""")]
    [InlineData("""{ "triggeredByUserId": "user-8" }""")]
    public async Task Another_origin_finds_nothing(string query)
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        await WriteAsync(app, "client_id=assistant,acting_for=user-9");

        Assert.Empty(
            await SearchAsync(
                app,
                System.Text.Json.JsonSerializer.Deserialize<AuditRecordsQuery>(
                    query,
                    System.Text.Json.JsonSerializerOptions.Web)!));
    }

    private static async Task WriteAsync(AuditApp app, string tokenClaims)
    {
        using var client = app.CreateClient(TestTenants.Acme, "user-42");
        client.DefaultRequestHeaders.Add(AuditApp.TokenClaimsHeader, tokenClaims);
        client.DefaultRequestHeaders.Add(AuditApp.UnitHeader, UnitId.ToString());
        using var response = await client.PostAsync(
            new Uri("/api/notes/notes?text=assistant%20note", UriKind.Relative),
            null,
            Token);
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
        await app.RelayAsync();   // the note's record and its message
        await app.RelayAsync();   // the record of the copy
    }

    private static async Task<IReadOnlyList<AuditRecordItem>> SearchAsync(AuditApp app, AuditRecordsQuery query)
    {
        using var client = app.CreateAuditor(TestTenants.Acme);
        using var response = await client.QueryAsJsonAsync(AuditRecords, query with { Module = "notes" }, Token);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return (await response.ReadPageAsync<AuditRecordItem>(Token)).Items;
    }

    private static string? TextOf(AuditRecordItem record) =>
        record.Changes.Single(change => change.Field == "text").NewValue?.Value;
}
