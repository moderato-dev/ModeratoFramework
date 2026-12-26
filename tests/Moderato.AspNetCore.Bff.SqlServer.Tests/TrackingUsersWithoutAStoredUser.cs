using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Moderato.AspNetCore.Bff.SqlServer.Tests;

/// <summary>The sessions of users the app does not store (Windows accounts) are in <c>bff.UserSessions</c>, so they can
/// be listed and ended too (ADR-0047).</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class TrackingUsersWithoutAStoredUser(
    SessionDatabase database
) : IClassFixture<SessionDatabase>
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_session_is_listed_with_where_it_was_started()
    {
        await using var app = CreateApp();
        var sessions = app.Services.GetRequiredService<IUserSessions>();

        await sessions.StartAsync(New("listed", "S-1-listed"), Cancellation);
        _time.Advance(TimeSpan.FromHours(1));
        await sessions.ContinueAsync("listed", _time.GetUtcNow().AddDays(1), Cancellation);

        var listed = Assert.Single(await sessions.ListAsync("S-1-listed", Cancellation));
        Assert.Equal(("listed", "windows", true), (listed.SessionId, listed.Scheme, listed.IsOpen));
        Assert.Equal(("Edge", "10.0.0.1"), (listed.UserAgent, listed.IpAddress));
        Assert.Equal(TimeSpan.FromHours(1), listed.LastSeenAt - listed.SignedInAt);
    }

    [Fact]
    public async Task An_ended_session_does_not_go_on()
    {
        await using var app = CreateApp();
        var sessions = app.Services.GetRequiredService<IUserSessions>();
        await sessions.StartAsync(New("ended", "S-1-ended"), Cancellation);
        await sessions.StartAsync(New("other", "S-1-ended"), Cancellation);

        await sessions.EndAsync(["ended"], Cancellation);

        var expiresAt = _time.GetUtcNow().AddDays(1);
        Assert.False(await sessions.ContinueAsync("ended", expiresAt, Cancellation));
        Assert.True(await sessions.ContinueAsync("other", expiresAt, Cancellation));
        Assert.False(await sessions.ContinueAsync("unknown", expiresAt, Cancellation));
        Assert.Equal(
            [("ended", false), ("other", true)],
            (await sessions.ListAsync("S-1-ended", Cancellation)).Select(s => (s.SessionId, s.IsOpen)).Order());
    }

    [Fact]
    public async Task An_expired_session_is_history_and_a_later_sign_in_deletes_it_after_90_days()
    {
        await using var app = CreateApp();
        var sessions = app.Services.GetRequiredService<IUserSessions>();
        await sessions.StartAsync(New("old", "S-1-old"), Cancellation);

        _time.Advance(TimeSpan.FromDays(2));
        var history = Assert.Single(await sessions.ListAsync("S-1-old", Cancellation));
        _time.Advance(TimeSpan.FromDays(90));
        await sessions.StartAsync(New("new", "S-1-new"), Cancellation);

        Assert.False(history.IsOpen);
        Assert.Empty(await sessions.ListAsync("S-1-old", Cancellation));
    }

    private NewUserSession New(string sessionId, string userId) =>
        new(sessionId, userId, BffDefaults.WindowsScheme, _time.GetUtcNow().AddDays(1))
        {
            UserAgent = "Edge",
            IpAddress = "10.0.0.1",
        };

    private WebApplication CreateApp()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = database.Database.ConnectionString
            });
        builder.Services.AddSingleton<TimeProvider>(_time);
        builder.AddModeratoBffSqlServerSessionStore("Default");
        return builder.Build();
    }
}
