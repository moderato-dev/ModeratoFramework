using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>Idle timeout (sliding, default 30 days) and absolute lifetime (default 90 days), ADR-0047.</summary>
public sealed class ExpiringTheSession
{
    private static readonly FakeOidcUser Jan = new("u-1", "Jan")
    {
        Tenant = "acme",
        TenantId = Guid.Parse(TestTenants.Acme),
        Roles = ["auditor"],
    };

    [Fact]
    public async Task The_session_ends_after_the_idle_timeout_without_requests()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);

        app.Time.Advance(TimeSpan.FromDays(31));
        using var response = await browser.FetchAsync("/bff/user");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_session_slides_for_30_days_by_default()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);

        for (var i = 0; i < 5; i++)
        {
            app.Time.Advance(TimeSpan.FromDays(25));
            using var response = await browser.FetchAsync("/bff/user");
            // 90 days absolute ends it at day 100
            Assert.Equal(i < 3 ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Requests_slide_the_idle_timeout()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Jan);

        for (var i = 0; i < 4; i++)
        {
            app.Time.Advance(TimeSpan.FromDays(20));
            using var response = await browser.FetchAsync("/bff/user");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task The_session_ends_after_the_absolute_lifetime_even_when_active()
    {
        await using var app = await BffApp.StartAsync(session: session =>
        {
            session.IdleTimeout = TimeSpan.FromMinutes(30);
            session.AbsoluteLifetime = TimeSpan.FromHours(1);
        });
        using var browser = await app.SignedInBrowserAsync(Jan);

        for (var i = 0; i < 3; i++)
        {
            app.Time.Advance(TimeSpan.FromMinutes(20));
            using var active = await browser.FetchAsync("/bff/user");
            Assert.Equal(i < 2 ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, active.StatusCode);
        }
    }

    [Fact]
    public async Task A_tenant_has_its_own_shorter_times()
    {
        await using var app = await BffApp.StartAsync(arrange: builder =>
            builder.Services.Configure<BffSessionSettings>(
                TestTenants.Acme,
                session => session.IdleTimeout = TimeSpan.FromHours(1)));
        using var acme = await app.SignedInBrowserAsync(Jan);
        using var globex = await app.SignedInBrowserAsync(
            new FakeOidcUser("u-2", "Eva") { Tenant = "globex", TenantId = Guid.Parse(TestTenants.Globex) });

        app.Time.Advance(TimeSpan.FromHours(2));
        using var ended = await acme.FetchAsync("/bff/user");
        using var open = await globex.FetchAsync("/bff/user");

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.OK), (ended.StatusCode, open.StatusCode));
    }

    [Fact]
    public async Task A_shorter_time_also_counts_for_the_sessions_that_are_open()
    {
        var idleTimeout = TimeSpan.FromDays(30);
        await using var app = await BffApp.StartAsync(session: session => session.IdleTimeout = idleTimeout);
        using var browser = await app.SignedInBrowserAsync(Jan);
        app.Time.Advance(TimeSpan.FromHours(2));

        idleTimeout = TimeSpan.FromHours(1);
        app.Services.GetRequiredService<IOptionsMonitorCache<BffSessionSettings>>().Clear();
        using var response = await browser.FetchAsync("/bff/user");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
