using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Moderato.MultiTenancy.Primitives;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>An open session asks the identity provider again after <see cref="BffSessionSettings.RecheckInterval"/>:
/// other groups change its rights, a blocked account ends it (ADR-0047).</summary>
public sealed class AskingTheProviderAgain
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);
    private static readonly FakeOidcUser Jan = User(TestTenants.Acme, "teller");

    [Fact]
    public async Task Another_group_changes_the_rights_of_the_open_session_within_the_interval()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);
        app.IdentityProvider.ChangeUser(Jan with { Roles = ["auditor"] });

        app.Time.Advance(Interval - TimeSpan.FromMinutes(1));
        var before = await browser.PermissionsAsync();
        app.Time.Advance(TimeSpan.FromMinutes(1));
        var after = await browser.PermissionsAsync();

        Assert.Equal([BffApp.OpenAccounts, BffApp.ReadAccounts], before!.Order());
        Assert.Equal([BffApp.ReadAccounts], after!);
        Assert.Equal([BffApp.ReadAccounts], (await browser.PermissionsAsync())!);
    }

    [Fact]
    public async Task A_blocked_account_loses_its_session_within_the_interval()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);
        app.IdentityProvider.BlockUser(Jan.Id);

        Assert.NotNull(await browser.PermissionsAsync());
        app.Time.Advance(Interval);

        Assert.Null(await browser.PermissionsAsync());
    }

    [Fact]
    public async Task Every_interval_asks_again_with_the_newest_refresh_token()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);

        for (var i = 0; i < 3; i++)
        {
            app.Time.Advance(Interval);
            Assert.NotNull(await browser.PermissionsAsync());
            Assert.Equal("refresh_token", app.IdentityProvider.LastTokenRequest["grant_type"]);
        }

        app.IdentityProvider.BlockUser(Jan.Id);
        app.Time.Advance(Interval);
        Assert.Null(await browser.PermissionsAsync());
    }

    [Fact]
    public async Task A_user_who_moved_to_another_tenant_signs_in_again()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);
        app.IdentityProvider.ChangeUser(User(TestTenants.Globex, "teller"));

        app.Time.Advance(Interval);

        Assert.Null(await browser.PermissionsAsync());
    }

    [Theory]
    [InlineData(null, false)]    // the app knows no members itself
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Taken_out_of_the_only_tenant_the_session_goes_on_only_for_a_member_the_app_knows(
        bool? isMember,
        bool isOpen)
    {
        await using var app = await BffApp.StartAsync(arrange: builder =>
        {
            if (isMember is { } answer)
                builder.Services.AddSingleton<ITenantMembership>(new Membership(answer));
        });
        using var browser = await app.SignedInBrowserAsync(Jan);
        app.IdentityProvider.ChangeUser(Jan with { TenantId = null });

        app.Time.Advance(Interval);

        Assert.Equal(isOpen, await browser.PermissionsAsync() is not null);
    }

    [Fact]
    public async Task A_provider_that_never_named_a_tenant_does_not_end_the_session()
    {
        var membership = new Membership(true);
        await using var app = await BffApp.StartAsync(
            arrange: builder => builder.Services.AddSingleton<ITenantMembership>(membership));
        using var browser = app.CreateBrowser();
        using var callback = await app.SignInAsync(browser, Jan with { TenantId = null }, tenant: TestTenants.Acme);
        membership.IsMember = false;

        app.Time.Advance(Interval);

        Assert.NotNull(await browser.PermissionsAsync());
        Assert.Equal("refresh_token", app.IdentityProvider.LastTokenRequest["grant_type"]);
    }

    [Theory]
    [InlineData(1, 24, 2)]   // idle for too long
    [InlineData(24, 1, 2)]   // open for too long
    public async Task After_the_idle_or_maximum_time_a_working_refresh_token_does_not_help(
        int idleHours,
        int maximumHours,
        int hoursLater)
    {
        await using var app = await BffApp.StartAsync(session: session =>
        {
            session.IdleTimeout = TimeSpan.FromHours(idleHours);
            session.AbsoluteLifetime = TimeSpan.FromHours(maximumHours);
        });
        using var browser = await app.SignedInBrowserAsync(Jan);

        app.Time.Advance(TimeSpan.FromHours(hoursLater));

        Assert.Null(await browser.PermissionsAsync());
        Assert.Equal("authorization_code", app.IdentityProvider.LastTokenRequest["grant_type"]);
    }

    [Fact]
    public async Task Without_an_answer_of_the_provider_the_session_goes_on_until_its_maximum_time_and_it_is_logged()
    {
        using var provider = new SwitchableProvider();
        var logs = new RecordedLogs();
        await using var app = await BffApp.StartAsync(
            arrange: builder =>
            {
                Through(builder, provider);
                builder.Logging.AddProvider(logs);
            },
            session: session => session.AbsoluteLifetime = TimeSpan.FromHours(1));
        provider.InnerHandler = app.IdentityProvider.CreateBackchannelHandler();
        using var browser = await app.SignedInBrowserAsync(Jan);
        app.IdentityProvider.BlockUser(Jan.Id);
        provider.IsDown = true;

        app.Time.Advance(TimeSpan.FromMinutes(50));
        var whileDown = await browser.PermissionsAsync();
        app.Time.Advance(TimeSpan.FromMinutes(10));
        var atTheMaximumTime = await browser.PermissionsAsync();

        Assert.NotNull(whileDown);
        Assert.Null(atTheMaximumTime);
        Assert.Contains(logs.All, log => log.Contains("gave no answer", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_provider_that_answers_again_is_asked_a_minute_later()
    {
        using var provider = new SwitchableProvider();
        await using var app = await BffApp.StartAsync(arrange: builder => Through(builder, provider));
        provider.InnerHandler = app.IdentityProvider.CreateBackchannelHandler();
        using var browser = await app.SignedInBrowserAsync(Jan);
        app.IdentityProvider.BlockUser(Jan.Id);
        provider.IsDown = true;
        app.Time.Advance(Interval);
        Assert.NotNull(await browser.PermissionsAsync());

        provider.IsDown = false;
        Assert.NotNull(await browser.PermissionsAsync());
        app.Time.Advance(TimeSpan.FromMinutes(1));

        Assert.Null(await browser.PermissionsAsync());
    }

    [Fact]
    public async Task Two_instances_that_ask_at_once_do_not_lose_the_session()
    {
        // Neither instance sees that the other is asking, and both ask with the same token before one is answered.
        var store = new StoreWithoutLeases();
        using var one = new SwitchableProvider();
        using var two = new SwitchableProvider();
        await using var first = await BffApp.StartAsync(arrange: builder => On(builder, store, one));
        store.Time = first.Time;
        one.InnerHandler = first.IdentityProvider.CreateBackchannelHandler();
        await using var second = await BffApp.StartAsync(
            arrange: builder => On(builder, store, two),
            otherInstanceOf: first);
        two.InnerHandler = first.IdentityProvider.CreateBackchannelHandler();
        using var browser = await first.SignedInBrowserAsync(Jan);
        using var sameBrowser = second.CreateBrowser();
        sameBrowser.SetCookie(Assert.Single(browser.Cookies, cookie => cookie.Name == "__Host-bff"));
        using var both = new Barrier(2);
        one.BeforeRefresh = two.BeforeRefresh = () => both.SignalAndWait(TimeSpan.FromSeconds(20));
        first.IdentityProvider.ChangeUser(Jan with { Roles = ["auditor"] });
        store.WaitForReadBetweenWrites();

        first.Time.Advance(Interval);
        var ct = TestContext.Current.CancellationToken;
        var answers = await Task.WhenAll(
            Task.Run(browser.PermissionsAsync, ct),
            Task.Run(sameBrowser.PermissionsAsync, ct));
        one.BeforeRefresh = two.BeforeRefresh = null;
        first.Time.Advance(Interval);

        Assert.All(answers, permissions => Assert.Equal([BffApp.ReadAccounts], permissions!));
        Assert.Equal((1, 1), (one.Refreshes, two.Refreshes));
        Assert.NotNull(await browser.PermissionsAsync());
        Assert.NotNull(await sameBrowser.PermissionsAsync());
    }

    [Fact]
    public async Task The_refresh_token_is_stored_encrypted_and_never_in_the_ticket()
    {
        var store = new StoreWithoutLeases();
        await using var app = await BffApp.StartAsync(
            arrange: builder => builder.Services.AddKeyedSingleton<IDistributedCache>(
                BffDefaults.SessionStoreKey,
                store));
        store.Time = app.Time;
        using var browser = await app.SignedInBrowserAsync(Jan);

        var ticket = await app.StoredTicketAsync(browser);
        app.Time.Advance(Interval);
        await browser.PermissionsAsync();
        var refreshToken = app.IdentityProvider.LastTokenRequest["refresh_token"];

        Assert.DoesNotContain(ticket.Properties.Items.Values, value => value?.Contains(
            refreshToken,
            StringComparison.Ordinal) == true);
        Assert.All(
            store.Written,
            value => Assert.DoesNotContain(
                refreshToken,
                System.Text.Encoding.UTF8.GetString(value),
                StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_tenant_asks_sooner_for_its_own_sessions()
    {
        await using var app = await BffApp.StartAsync(arrange: builder =>
            builder.Services.Configure<BffSessionSettings>(
                TestTenants.Acme,
                session => session.RecheckInterval = TimeSpan.FromMinutes(5)));
        using var acme = await app.SignedInBrowserAsync(Jan);
        app.IdentityProvider.BlockUser(Jan.Id);

        app.Time.Advance(TimeSpan.FromMinutes(5));

        Assert.Null(await acme.PermissionsAsync());
    }

    [Theory]
    [InlineData(nameof(BffSessionSettings.RecheckInterval))]
    [InlineData(nameof(BffSessionSettings.IdleTimeout))]
    [InlineData(nameof(BffSessionSettings.AbsoluteLifetime))]
    public async Task A_tenant_cannot_set_a_longer_time_than_the_app(string setting)
    {
        await using var app = await BffApp.StartAsync(
            arrange: builder => builder.Services.AddSingleton<ISettingValueSource>(new LongerTimesOfAcme()));
        var settings = app.Services.GetRequiredService<IOptionsMonitor<BffSessionSettings>>();
        var property = typeof(BffSessionSettings).GetProperty(setting)!;

        Assert.Equal(property.GetValue(settings.CurrentValue), property.GetValue(settings.Get(TestTenants.Acme)));
    }

    private static FakeOidcUser User(string tenant, string role) =>
        new("u-1", "Jan") { TenantId = Guid.Parse(tenant), Roles = [role] };

    private static void Through(WebApplicationBuilder builder, SwitchableProvider provider) =>
        builder.Services.Configure<OpenIdConnectOptions>(
            BffDefaults.OpenIdConnectScheme,
            oidc => oidc.BackchannelHttpHandler = provider);

    private static void On(WebApplicationBuilder builder, IDistributedCache store, SwitchableProvider provider)
    {
        builder.Services.AddKeyedSingleton(BffDefaults.SessionStoreKey, store);
        Through(builder, provider);
    }

    private sealed class Membership(
        bool isMember
    ) : ITenantMembership
    {
        public bool IsMember { get; set; } = isMember;

        public ValueTask<bool> IsMemberAsync(
            ClaimsPrincipal signIn,
            string scheme,
            TenantId tenant,
            CancellationToken ct) => ValueTask.FromResult(IsMember);
    }

    private sealed class LongerTimesOfAcme : ISettingValueSource
    {
        public string? Find(SettingLayer layer, string scope, string key) =>
            layer == SettingLayer.Tenant
            && scope == TestTenants.Acme
            && key.StartsWith(BffSessionSettings.Section, StringComparison.Ordinal)
            && !key.EndsWith(nameof(BffSessionSettings.LockAfter), StringComparison.Ordinal)
                ? "\"300.00:00:00\""
                : null;

        public StoredSettingLimit? FindLimit(SettingLayer layer, string scope, string key) => null;

        public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);
    }

    // The way to the provider, which can be down.
    private sealed class SwitchableProvider : DelegatingHandler
    {
        public bool IsDown { get; set; }

        public Action? BeforeRefresh { get; set; }

        public int Refreshes { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (IsDown)
                throw new HttpRequestException("The provider is down.");

            if (request.Content is not null
                && (await request.Content.ReadAsStringAsync(ct)).Contains(
                    "grant_type=refresh",
                    StringComparison.Ordinal)
                && BeforeRefresh is { } wait)
            {
                Refreshes++;
                wait();
            }

            return await base.SendAsync(request, ct);
        }
    }

    private sealed class StoreWithoutLeases : IDistributedCache
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<byte[]> _written = [];
        private FakeTimeCache? _cache;
        private TaskCompletionSource? _readBetween;
        private int _tokenWrites;

        // The second write of the tokens waits until the other instance has read the first one.
        public void WaitForReadBetweenWrites()
        {
            _tokenWrites = 0;
            _readBetween = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public TimeProvider Time { set => _cache = new FakeTimeCache(value); }

        public IReadOnlyCollection<byte[]> Written => _written;

        public byte[]? Get(string key) => throw new NotSupportedException();

        public async Task<byte[]?> GetAsync(string key, CancellationToken token = default)
        {
            if (key.StartsWith("bff:p:l:", StringComparison.Ordinal))
                return null;

            var isBetween = IsTokens(key) && Volatile.Read(ref _tokenWrites) == 1;
            var value = await _cache!.GetAsync(key, token);
            if (isBetween)
                _readBetween?.TrySetResult();
            return value;
        }

        public void Refresh(string key) => _cache!.Refresh(key);

        public Task RefreshAsync(string key, CancellationToken token = default) => _cache!.RefreshAsync(key, token);

        public void Remove(string key) => _cache!.Remove(key);

        public Task RemoveAsync(string key, CancellationToken token = default) => _cache!.RemoveAsync(key, token);

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) =>
            throw new NotSupportedException();

        public async Task SetAsync(
            string key,
            byte[] value,
            DistributedCacheEntryOptions options,
            CancellationToken token = default)
        {
            _written.Enqueue(value);
            if (IsTokens(key) && _readBetween is { } read && Volatile.Read(ref _tokenWrites) == 1)
                await read.Task.WaitAsync(TimeSpan.FromSeconds(20), token);
            await _cache!.SetAsync(key, value, options, token);
            if (IsTokens(key))
                Interlocked.Increment(ref _tokenWrites);
        }

        private static bool IsTokens(string key) => key.StartsWith("bff:p:t:", StringComparison.Ordinal);
    }
}
