using System.Net;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// Module endpoints on the same host, authenticated by the session cookie; the shell's fetches carry <c>X-CSRF: 1</c>.
/// </summary>
public sealed class ProtectingTheApi
{
    private static readonly FakeOidcUser Auditor = new("u-1", "Jan")
    {
        Tenant = "acme",
        TenantId = Guid.Parse(TestTenants.Acme),
        Roles = ["auditor"],
    };

    [Fact]
    public async Task Without_a_session_the_api_answers_401_problem_details_not_a_redirect()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.FetchAsync("/accounts");

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task A_missing_permission_answers_403_problem_details_not_a_redirect()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Auditor);

        using var response = await browser.FetchAsync("/accounts", HttpMethod.Post);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden);
        Assert.Null(response.Headers.Location);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("QUERY")]
    public async Task With_the_session_cookie_every_method_needs_the_csrf_header(string method)
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Auditor);

        using var response = await browser.FetchAsync("/accounts", new HttpMethod(method), hasCsrfHeader: false);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.CsrfHeaderRequired);
    }

    [Fact]
    public async Task With_the_session_cookie_and_the_csrf_header_the_api_answers()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Auditor);

        using var response = await browser.FetchAsync("/accounts");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Requests_without_the_session_cookie_need_no_csrf_header_as_there_is_no_credential_to_abuse()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.FetchAsync("/status", hasCsrfHeader: false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Endpoints_outside_the_convention_need_no_csrf_header()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = await app.SignedInBrowserAsync(Auditor);

        using var response = await browser.NavigateAsync("/not-an-api");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
