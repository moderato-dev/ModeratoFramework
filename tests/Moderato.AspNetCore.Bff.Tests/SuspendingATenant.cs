using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Auditing.Abstractions;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff.Tests;

public sealed class SuspendingATenant
{
    private static readonly FakeOidcUser Jan = new("u-1", "Jan")
    {
        Tenant = "acme",
        TenantId = Guid.Parse(TestTenants.Acme),
        Roles = ["auditor"],
    };

    private readonly Tenants _tenants = new();
    private readonly RecordedSecurityEvents _events = new();

    private Task<BffApp> StartAsync() => BffApp.StartAsync(
        arrange: builder => builder.Services
            .Replace(ServiceDescriptor.Singleton<ITenantCatalog>(_tenants))
            .AddSingleton<ISecurityEventRecorder>(_events));

    [Fact]
    public async Task Open_sessions_end_and_stay_ended_after_the_suspension_is_lifted()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);

        _tenants.Status = TenantStatus.Suspended;
        using var suspended = await browser.FetchAsync("/accounts");
        _tenants.Status = TenantStatus.Active;
        using var lifted = await browser.FetchAsync("/bff/user");

        Assert.Equal(HttpStatusCode.Unauthorized, suspended.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, lifted.StatusCode);
        Assert.Equal([SecurityEventKeys.SignedIn], _events.All.Select(e => e.Key));
    }

    [Fact]
    public async Task Signing_in_ends_on_a_page_that_says_so_without_a_session()
    {
        _tenants.Status = TenantStatus.Suspended;
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, Jan);
        using var page = await browser.NavigateAsync(callback.Headers.Location!.ToString());
        using var user = await browser.FetchAsync("/bff/user");

        Assert.Equal(BffDefaults.TenantSuspendedPath, callback.Headers.Location.ToString());
        Assert.Contains(
            "This organisation is suspended.",
            await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
        Assert.Equal("no-store", page.Headers.CacheControl!.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, user.StatusCode);
        var failed = Assert.Single(_events.All);
        Assert.Equal(
            (SecurityEventKeys.SignInFailed, "tenant-suspended", Guid.Parse(TestTenants.Acme), "u-1"),
            (failed.Key, failed.Parameters["reason"].Value, failed.TenantId!.Value, failed.AccountUserId));
    }

    private sealed class Tenants : ITenantCatalog
    {
        public TenantStatus Status { get; set; }

        private TenantInfo Acme => new(TenantId.Parse(TestTenants.Acme, null), TenantSlug.From("acme"), "Acme")
        {
            Status = Status,
        };

        public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TenantInfo>>([Acme]);

        public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(Acme.Id == tenantId ? Acme : null);
    }
}
