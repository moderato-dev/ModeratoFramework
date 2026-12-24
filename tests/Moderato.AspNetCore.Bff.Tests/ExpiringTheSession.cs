using System.Net;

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
        await using var app = await BffApp.StartAsync(configure: options =>
        {
            options.IdleTimeout = TimeSpan.FromMinutes(30);
            options.AbsoluteLifetime = TimeSpan.FromHours(1);
        });
        using var browser = await app.SignedInBrowserAsync(Jan);

        for (var i = 0; i < 3; i++)
        {
            app.Time.Advance(TimeSpan.FromMinutes(20));
            using var active = await browser.FetchAsync("/bff/user");
            Assert.Equal(i < 2 ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, active.StatusCode);
        }
    }
}
