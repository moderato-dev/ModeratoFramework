using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// The session-expired dialog signs in in a new tab that lands on <c>/bff/signed-in</c>: it tells the other tabs and
/// closes itself (ADR-0047).
/// </summary>
public sealed class ClosingTheSignInTab
{
    [Fact]
    public async Task The_signed_in_page_tells_the_other_tabs_on_the_session_channel_and_closes_itself()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.NavigateAsync(BffDefaults.SignedInPath);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains("new BroadcastChannel('moderato-session')", html, StringComparison.Ordinal);
        Assert.Contains("postMessage('signed-in')", html, StringComparison.Ordinal);
        Assert.Contains("window.close()", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_signed_in_page_runs_only_its_own_script_and_is_not_cached()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.NavigateAsync(BffDefaults.SignedInPath);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        var script = Regex.Match(html, "<script>(.*?)</script>", RegexOptions.Singleline).Groups[1].Value;
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script)));
        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains($"script-src 'sha256-{hash}'", csp, StringComparison.Ordinal);
        Assert.Contains("default-src 'none'", csp, StringComparison.Ordinal);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
    }
}
