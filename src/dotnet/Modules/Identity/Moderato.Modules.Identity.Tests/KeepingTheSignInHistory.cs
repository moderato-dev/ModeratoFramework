using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class KeepingTheSignInHistory(
    IdentityDatabase database
) : IClassFixture<IdentityDatabase>
{
    private const string Device = "Mozilla/5.0 Firefox/147.0";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_sign_in_keeps_the_time_the_device_and_the_address()
    {
        await using var app = await StartAsync();
        var user = await CreateUserAsync(app);
        var sessions = app.Services.GetRequiredService<IUserSessions>();
        var signedInAt = app.Time.GetUtcNow();

        var isKnown = await sessions.StartAsync(Session(app, user, "history-1"), Cancel);
        app.Time.Advance(TimeSpan.FromMinutes(10));
        var isOpen = await sessions.ContinueAsync("history-1", app.Time.GetUtcNow().AddDays(1), Cancel);

        var session = Assert.Single(await sessions.ListAsync(user, Cancel));
        Assert.True(isKnown && isOpen && session.IsOpen);
        Assert.Equal(
            (signedInAt, signedInAt.AddMinutes(10), "local", Device, "203.0.113.7"),
            (session.SignedInAt, session.LastSeenAt, session.Scheme, session.UserAgent, session.IpAddress));
    }

    [Fact]
    public async Task A_session_that_ended_stays_in_the_history()
    {
        await using var app = await StartAsync();
        var user = await CreateUserAsync(app);
        var sessions = app.Services.GetRequiredService<IUserSessions>();
        await sessions.StartAsync(Session(app, user, "ended-1"), Cancel);

        await sessions.EndAsync(["ended-1"], Cancel);

        Assert.False(await sessions.ContinueAsync("ended-1", app.Time.GetUtcNow().AddDays(1), Cancel));
        Assert.False(Assert.Single(await sessions.ListAsync(user, Cancel)).IsOpen);
    }

    [Fact]
    public async Task A_user_that_the_module_does_not_know_has_no_history()
    {
        await using var app = await StartAsync();
        var sessions = app.Services.GetRequiredService<IUserSessions>();

        Assert.False(await sessions.StartAsync(Session(app, "pairwise-subject", "unknown-1"), Cancel));
        Assert.False(await sessions.StartAsync(Session(app, Guid.NewGuid().ToString(), "unknown-2"), Cancel));
    }

    [Fact]
    public async Task Older_sign_ins_go_after_90_days_and_an_open_one_loses_its_device_and_address()
    {
        await using var app = await StartAsync();
        var user = await CreateUserAsync(app);
        var sessions = app.Services.GetRequiredService<IUserSessions>();
        await sessions.StartAsync(Session(app, user, "old-open", days: 400), Cancel);
        await sessions.StartAsync(Session(app, user, "old-ended"), Cancel);
        await sessions.EndAsync(["old-ended"], Cancel);
        app.Time.Advance(TimeSpan.FromDays(89));
        await sessions.StartAsync(Session(app, user, "recent"), Cancel);
        await CleanUpAsync(app);
        var after89Days = (await sessions.ListAsync(user, Cancel)).Count;

        app.Time.Advance(TimeSpan.FromDays(2));
        await CleanUpAsync(app);

        Assert.Equal(3, after89Days);
        var kept = await sessions.ListAsync(user, Cancel);
        Assert.Equal(["recent", "old-open"], kept.Select(session => session.SessionId));
        Assert.Equal(
            [(Device, "203.0.113.7"), (null, null)],
            kept.Select(session => (session.UserAgent, session.IpAddress)));
        Assert.True(kept[1].IsOpen);
    }

    [Fact]
    public async Task The_app_chooses_another_time()
    {
        await using var app = await StartAsync(identity => identity.KeepSignInHistoryFor(TimeSpan.FromDays(7)));
        var user = await CreateUserAsync(app);
        var sessions = app.Services.GetRequiredService<IUserSessions>();
        await sessions.StartAsync(Session(app, user, "week-1", days: 1), Cancel);

        app.Time.Advance(TimeSpan.FromDays(8));
        await CleanUpAsync(app);

        Assert.Empty(await sessions.ListAsync(user, Cancel));
    }

    private static Task CleanUpAsync(IdentityApp app) =>
        app.Services.GetRequiredService<SignInHistoryCleanup>().RunAsync(Cancel);

    private static NewUserSession Session(IdentityApp app, string user, string session, int days = 1) =>
        new(session, user, "local", app.Time.GetUtcNow().AddDays(days))
        {
            UserAgent = Device,
            IpAddress = "203.0.113.7",
        };

    private static async Task<string> CreateUserAsync(IdentityApp app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var user = new AppUser(AppUserId.New(app.Time), "History");
        await scope.ServiceProvider.GetRequiredService<IAppUserStore>().CreateAsync(
            user,
            new("oidc", user.Id.ToString(), "Oidc"),
            Cancel);
        return user.Id.ToString();
    }

    private Task<IdentityApp> StartAsync(Action<IdentityModuleBuilder>? configure = null) => IdentityApp.StartAsync(
        settings: IdentityApp.OpenSignIn,
        store: builder =>
        {
            builder.AddMessagingWithoutRelay();
            builder.AddIdentityModule(identity =>
            {
                identity.UseSqlServer(database.Database.ConnectionString);
                configure?.Invoke(identity);
            });
        },
        isMultiTenant: false);
}
