using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.AspNetCore.Bff;
using Moderato.Auditing.Abstractions;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Identity.Tests;

public sealed class RecordingSecurityEvents
{
    private readonly RecordedSecurityEvents _events = new();

    [Fact]
    public async Task A_sign_in_is_recorded_for_the_app_user_in_its_tenant()
    {
        await using var app = await StartAsync();

        using var browser = await app.PersonaBrowserAsync("teller");

        var user = await app.Users.FindByLoginAsync(
            IdentityDefaults.PersonaScheme,
            "teller",
            TestContext.Current.CancellationToken);
        var signedIn = Assert.Single(_events.All, e => e.Key == SecurityEventKeys.SignedIn);
        Assert.Equal(
            (user!.Id.ToString(), Guid.Parse(TestTenants.Acme)),
            (signedIn.AccountUserId, signedIn.TenantId));
    }

    [Fact]
    public async Task The_sign_in_of_a_disabled_user_is_recorded_as_failed()
    {
        await using var app = await StartAsync();
        var user = await SigningInWithOpenIdConnect.AddUserAsync(app, "d-1", roles: ["teller"]);
        await app.Users.UpdateAsync(user with { IsEnabled = false }, TestContext.Current.CancellationToken);
        using var browser = app.CreateBrowser();

        using var refused = await app.SignInAsync(browser, new FakeOidcUser("d-1", "Disabled"));

        Assert.Equal(BffDefaults.SignInRefusedPath, refused.Headers.Location!.OriginalString);
        var failed = Assert.Single(_events.All);
        Assert.Equal(
            (SecurityEventKeys.SignInFailed, user.Id.ToString(), "disabled"),
            (failed.Key, failed.AccountUserId, failed.Parameters["reason"].Value));
    }

    [Fact]
    public async Task A_refused_unknown_login_is_recorded_without_who_it_was()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var refused = await app.SignInAsync(browser, new FakeOidcUser("stranger-1", "Sam Stranger"));

        var failed = Assert.Single(_events.All);
        Assert.Equal((SecurityEventKeys.SignInFailed, (string?)null), (failed.Key, failed.AccountUserId));
        Assert.Equal(["reason", "scheme"], failed.Parameters.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_refused_sign_in_is_recorded_in_the_requested_tenant_of_a_user_with_several()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        var user = new FakeOidcUser("stranger-1", "Sam Stranger")
        {
            Claims = new JsonObject { ["tenant_id"] = new JsonArray(TestTenants.Acme, TestTenants.Globex) },
        };

        using var refused = await app.SignInAsync(browser, user, TestTenants.Globex);

        Assert.Equal(BffDefaults.SignInRefusedPath, refused.Headers.Location!.OriginalString);
        var failed = Assert.Single(_events.All);
        Assert.Equal(
            (SecurityEventKeys.SignInFailed, Guid.Parse(TestTenants.Globex)),
            (failed.Key, failed.TenantId));
    }

    [Fact]
    public async Task A_persona_of_another_tenant_is_recorded_in_the_requested_one()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var refused = await browser.NavigateAsync(
            $"/bff/login?scheme=persona&persona=teller&tenant={TestTenants.Globex}");

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        AssertRefused("other-tenant", Guid.Parse(TestTenants.Globex));
    }

    [Fact]
    public async Task A_persona_of_a_suspended_tenant_is_refused_and_recorded()
    {
        await using var app = await IdentityApp.StartAsync(
            identity => identity.AddPersonaSignIn(),
            arrange: builder => builder.Services
                .AddSingleton<ISecurityEventRecorder>(_events)
                .Replace(ServiceDescriptor.Singleton<ITenantCatalog>(new SuspendedAcme())));
        using var browser = app.CreateBrowser();

        using var refused = await browser.NavigateAsync("/bff/login?scheme=persona&persona=teller");

        Assert.Equal(BffDefaults.TenantSuspendedPath, refused.Headers.Location!.ToString());
        Assert.Empty(browser.Cookies);
        AssertRefused("tenant-suspended", Guid.Parse(TestTenants.Acme));
    }

    [Fact]
    public async Task A_sign_in_to_a_tenant_the_app_does_not_know_is_recorded_without_a_tenant()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var refused = await app.SignInAsync(
            browser,
            new FakeOidcUser("u-9", "Una") { TenantId = Guid.Parse(TestTenants.Initech) });

        Assert.Equal(BffDefaults.SignInRefusedPath, refused.Headers.Location!.OriginalString);
        AssertRefused("unknown-tenant", tenant: null);
    }

    private void AssertRefused(string reason, Guid? tenant)
    {
        var failed = Assert.Single(_events.All);
        Assert.Equal(
            (SecurityEventKeys.SignInFailed, reason, tenant, (string?)null),
            (failed.Key, failed.Parameters["reason"].Value, failed.TenantId, failed.AccountUserId));
    }

    private Task<IdentityApp> StartAsync() => IdentityApp.StartAsync(
        identity => identity.AddPersonaSignIn(),
        arrange: builder => builder.Services.AddSingleton<ISecurityEventRecorder>(_events));

    private sealed class SuspendedAcme : ITenantCatalog
    {
        private static readonly TenantInfo Acme = new(
            TenantId.Parse(TestTenants.Acme, null),
            TenantSlug.From("acme"),
            "Acme")
        {
            Status = TenantStatus.Suspended,
        };

        public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TenantInfo>>([Acme]);

        public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(Acme.Id == tenantId ? Acme : null);
    }
}
