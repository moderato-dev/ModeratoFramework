using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Moderato.Context;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// A browser against the app on https://app.test: keeps cookies (Secure ones too), never follows redirects, sends
/// <c>X-CSRF: 1</c> only when asked, as the shell does on fetches and never on navigations. Cookies expire on the
/// test's clock (not the real one), so the whole test runs on the fixture's fake time.
/// </summary>
internal sealed class Browser : IDisposable
{
    public static readonly Uri Origin = new("https://app.test/");

    private static readonly HttpRequestOptionsKey<bool> IsCrossSite = new("cross-site");

    private readonly HttpClient _client;

    private readonly Dictionary<string, BrowserCookie> _cookies = new(StringComparer.Ordinal);
    private readonly TimeProvider _time;

    public Browser(TestServer server, TimeProvider time)
    {
        _time = time;
        _client = new HttpClient(new CookieJar(this) { InnerHandler = server.CreateHandler() }, disposeHandler: true)
        {
            BaseAddress = Origin
        };
    }

    /// <summary>The cookies the browser still holds at the test clock's current time.</summary>
    public IReadOnlyList<BrowserCookie> Cookies => [.. _cookies.Values.Where(cookie => !IsExpired(cookie))];

    /// <summary>A full-page navigation: no custom headers.</summary>
    public Task<HttpResponseMessage> NavigateAsync(string pathOrUrl) =>
        SendAsync(HttpMethod.Get, pathOrUrl, hasCsrfHeader: false);

    /// <summary>
    /// A full-page navigation that answers an authentication challenge (<c>Authorization</c>, e.g. Negotiate), as the
    /// browser does.
    /// </summary>
    public Task<HttpResponseMessage> NavigateAsync(
        string pathOrUrl,
        System.Net.Http.Headers.AuthenticationHeaderValue authorization) =>
        SendAsync(HttpMethod.Get, pathOrUrl, hasCsrfHeader: false, authorization);

    /// <summary>A fetch of the shell: <c>X-CSRF: 1</c> unless <paramref name="hasCsrfHeader"/> is false.</summary>
    public Task<HttpResponseMessage> FetchAsync(
        string path,
        HttpMethod? method = null,
        bool hasCsrfHeader = true,
        string? tenantHeader = null) =>
        SendAsync(method ?? HttpMethod.Get, path, hasCsrfHeader, tenantHeader: tenantHeader);

    /// <summary>A link or an image of a page: the browser adds <c>Sec-Fetch-Site</c>, never <c>X-CSRF</c>.</summary>
    public async Task<HttpResponseMessage> OpenAsync(string path, string? fetchSite)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        if (fetchSite is not null)
            request.Headers.Add("Sec-Fetch-Site", fetchSite);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>A fetch of the shell with a JSON body and, for a change, the version it read
    /// (<c>If-Match</c>).</summary>
    public async Task<HttpResponseMessage> SendJsonAsync(
        HttpMethod method,
        string path,
        object? body = null,
        long? version = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.RelativeOrAbsolute));
        request.Headers.Add("X-CSRF", "1");
        request.Headers.Add("Origin", Origin.GetLeftPart(UriPartial.Authority));
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (version is not null)
            request.Headers.IfMatch.Add(new System.Net.Http.Headers.EntityTagHeaderValue($"\"{version}\""));
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>An upload of the shell: the file as the body.</summary>
    public async Task<HttpResponseMessage> PutContentAsync(string path, byte[] content)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(path, UriKind.Relative))
        {
            Content = new ByteArrayContent(content)
        };
        request.Headers.Add("X-CSRF", "1");
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>What the sign-in page would show now.</summary>
    public async Task<JsonElement> SignInStateAsync(string query = "", string at = "")
    {
        using var response = await FetchAsync($"{at}{BffDefaults.SignInStepsPath}{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    /// <summary>A form post; <paramref name="isCrossSite"/>: the identity provider's auto-submitted one back to the
    /// app, without the <c>SameSite=Strict</c> cookies.</summary>
    public async Task<HttpResponseMessage> PostFormAsync(
        Uri url,
        IReadOnlyDictionary<string, string> fields,
        bool isCrossSite = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(fields)
        };
        request.Options.Set(IsCrossSite, isCrossSite);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>The permissions of the session; <see langword="null"/>: there is no session any more.</summary>
    public async Task<IReadOnlyList<string>?> PermissionsAsync()
    {
        using var response = await FetchAsync(BffDefaults.UserPath);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return null;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [
            .. (await response.JsonAsync()).GetProperty("permissions").EnumerateArray()
                .Select(permission => permission.GetString()!),
        ];
    }

    /// <summary>Puts a cookie back, as someone who copied it would.</summary>
    public void SetCookie(BrowserCookie cookie) => _cookies[cookie.Name] = cookie;

    public void Dispose() => _client.Dispose();

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string pathOrUrl,
        bool hasCsrfHeader,
        System.Net.Http.Headers.AuthenticationHeaderValue? authorization = null,
        string? tenantHeader = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(pathOrUrl, UriKind.RelativeOrAbsolute));
        request.Headers.Authorization = authorization;
        if (hasCsrfHeader)
            request.Headers.Add("X-CSRF", "1");
        if (tenantHeader is not null)
            request.Headers.Add(ContextHeaders.TenantId, tenantHeader);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private bool IsExpired(BrowserCookie cookie) => cookie.Expires is { } expires && expires <= _time.GetUtcNow();

    private string CookieHeader(Uri uri, bool isCrossSite) => string.Join(
        "; ",
        Cookies.Where(cookie => !(isCrossSite && cookie.IsStrict)
            && uri.AbsolutePath.StartsWith(cookie.Path, StringComparison.Ordinal))
            .Select(cookie => $"{cookie.Name}={cookie.Value}"));

    // Name=value; Path=…; Expires=…; Max-Age=…; other attributes are kept by the server's rules (Secure, HttpOnly,
    // SameSite).
    private void Store(string setCookie)
    {
        var parts = setCookie.Split(';', StringSplitOptions.TrimEntries);
        var separator = parts[0].IndexOf('=', StringComparison.Ordinal);
        var name = parts[0][..separator];
        var value = parts[0][(separator + 1)..];
        var path = "/";
        var isStrict = false;
        DateTimeOffset? expires = null;
        foreach (var attribute in parts.Skip(1))
        {
            var (key, attributeValue) = attribute.IndexOf('=', StringComparison.Ordinal) is var i and >= 0
                ? (attribute[..i], attribute[(i + 1)..])
                : (attribute, "");
            if (key.Equals("path", StringComparison.OrdinalIgnoreCase))
                path = attributeValue;
            else if (key.Equals("samesite", StringComparison.OrdinalIgnoreCase))
                isStrict = attributeValue.Equals("strict", StringComparison.OrdinalIgnoreCase);
            else if (key.Equals("max-age", StringComparison.OrdinalIgnoreCase))
                expires = _time.GetUtcNow().AddSeconds(int.Parse(attributeValue, CultureInfo.InvariantCulture));
            else if (key.Equals("expires", StringComparison.OrdinalIgnoreCase) && expires is null)
                expires = DateTimeOffset.Parse(
                    attributeValue,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal);
        }

        _cookies[name] = new BrowserCookie(name, value, path, expires, isStrict);
        if (IsExpired(_cookies[name]))
            _cookies.Remove(name);
    }

    private sealed class CookieJar(
        Browser browser
    ) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var header = browser.CookieHeader(
                request.RequestUri!,
                request.Options.TryGetValue(IsCrossSite, out var isCrossSite) && isCrossSite);
            if (header.Length > 0)
                request.Headers.Add("Cookie", header);
            var response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
            {
                foreach (var setCookie in setCookies)
                    browser.Store(setCookie);
            }

            return response;
        }
    }
}

/// <summary>A cookie the browser holds.</summary>
internal sealed record BrowserCookie(
    string Name,
    string Value,
    string Path,
    DateTimeOffset? Expires,
    bool IsStrict
);

internal static class JsonResponse
{
    /// <summary>The body, also when an assertion read it already.</summary>
    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response) =>
        JsonElement.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
}
