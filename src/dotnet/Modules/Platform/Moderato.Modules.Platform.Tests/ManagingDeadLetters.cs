using System.Net;
using System.Text.Json;
using Moderato.Modules.Platform.Contracts.Responses;
using Moderato.Modules.Platform.Contracts;
using Moderato.Modules.Platform.Tests.Fixtures;

namespace Moderato.Modules.Platform.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingDeadLetters(
    PlatformDatabase database
) : IClassFixture<PlatformDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_list_shows_type_time_error_attempts_source_and_tenant_of_messages_and_jobs()
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);

        using var response = await app.QueryAsync("/dead-letters", new { });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = JsonElement.Parse(await response.Content.ReadAsStringAsync(Token))
            .GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        var job = items[0];
        Assert.Equal(("Job", "mail.send-mail", "mail", 3), (
            job.GetProperty("kind").GetString(),
            job.GetProperty("type").GetString(),
            job.GetProperty("source").GetString(),
            job.GetProperty("attempts").GetInt32()));
        var message = items[1];
        Assert.Equal("payments.payment-succeeded.v1", message.GetProperty("type").GetString());
        Assert.Equal("0193f000-0000-7000-8000-00000000000a", message.GetProperty("tenantId").GetString());
        Assert.False(message.TryGetProperty("body", out _));
    }

    [Fact]
    public async Task The_list_never_repeats_a_field_value_of_the_error_or_the_content()
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);

        using var response = await app.QueryAsync("/dead-letters", new { });

        var text = await response.Content.ReadAsStringAsync(Token);
        Assert.DoesNotContain("BE68539007547034", text, StringComparison.Ordinal);
        Assert.Contains("\"error\":\"Rejected\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_list_needs_the_read_permission()
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);

        using var response = await app.QueryAsync(
            "/dead-letters",
            new { },
            PlatformPermissions.DeadLettersContent);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task The_content_is_refused_without_its_own_permission_and_nothing_is_recorded()
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);

        using var response = await app.QueryAsync(
            "/dead-letters/content",
            new { kind = "message", id = "message-1" },
            PlatformPermissions.DeadLettersRead,
            PlatformPermissions.DeadLettersReplay,
            PlatformPermissions.DeadLettersDiscard);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(await app.AuditAsync());
    }

    [Fact]
    public async Task Viewing_the_content_shows_it_and_is_in_the_audit_with_who_and_which_message()
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);

        using var response = await app.QueryAsync("/dead-letters/content", new { kind = "message", id = "message-1" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadFromJsonAsync<DeadLetterContentResponse>(Token);
        Assert.Equal(FakeDeadLetters.SecretBody, content!.Body);
        Assert.Equal(FakeDeadLetters.Error, content.Error);
        var audit = Assert.Single(await app.AuditAsync());
        Assert.Equal(
            ("audit.platform.dead-letter-content-viewed", "message-1", "operator-1"),
            (audit.ScopeKey, audit.EntityId, audit.UserId));
    }

    [Fact]
    public async Task Replaying_delivers_the_message_again_once_and_is_in_the_audit()
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);

        using var first = await app.PostAsync("/dead-letters/replay", new { kind = "message", id = "message-1" });
        using var second = await app.PostAsync("/dead-letters/replay", new { kind = "message", id = "message-1" });

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
        Assert.Equal(["message-1"], app.DeadLetters.Replayed);
        var audit = Assert.Single(await app.AuditAsync());
        Assert.Equal(
            ("audit.platform.dead-letter-replayed", "message-1", "operator-1"),
            (audit.ScopeKey, audit.EntityId, audit.UserId));
    }

    [Fact]
    public async Task Discarding_a_job_removes_it_and_is_in_the_audit()
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);

        using var response = await app.PostAsync("/dead-letters/discard", new { kind = "job", id = "job-7" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var audit = Assert.Single(await app.AuditAsync());
        Assert.Equal(
            ("audit.platform.dead-letter-discarded", "job-7", "operator-1"),
            (audit.ScopeKey, audit.EntityId, audit.UserId));
    }

    [Fact]
    public async Task Replay_and_discard_need_their_own_permissions()
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);
        var read = PlatformPermissions.DeadLettersRead;

        using var replay = await app.PostAsync("/dead-letters/replay", new { kind = "job", id = "job-7" }, read);
        using var discard = await app.PostAsync("/dead-letters/discard", new { kind = "job", id = "job-7" }, read);

        Assert.Equal(HttpStatusCode.Forbidden, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, discard.StatusCode);
        Assert.Empty(await app.AuditAsync());
    }
}
