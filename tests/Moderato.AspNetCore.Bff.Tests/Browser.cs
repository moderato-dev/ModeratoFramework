using System.Net;
using Microsoft.AspNetCore.TestHost;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// A browser against the app on https://app.test: keeps cookies (Secure ones too), never follows redirects, sends
/// <c>X-CSRF: 1</c> only when asked, as the shell does on fetches and never on navigations.
/// </summary>
internal sealed class Browser : IDisposable
{
    public static readonly Uri Origin = new("https://app.test/");

    private readonly HttpClient _client;

    public Browser(TestServer server)
    {
#pragma warning disable CA2000 // The client owns the handler chain and disposes it (disposeHandler: true).
        _client = new HttpClient(new CookieJar(Cookies) { InnerHandler = server.CreateHandler() }, disposeHandler: true) { BaseAddress = Origin };
#pragma warning restore CA2000
    }

    public CookieContainer Cookies { get; } = new();

    /// <summary>A full-page navigation: no custom headers.</summary>
    public Task<HttpResponseMessage> NavigateAsync(string pathOrUrl) => SendAsync(HttpMethod.Get, pathOrUrl, hasCsrfHeader: false);

    /// <summary>A fetch of the shell: <c>X-CSRF: 1</c> unless <paramref name="hasCsrfHeader"/> is false.</summary>
    public Task<HttpResponseMessage> FetchAsync(string path, HttpMethod? method = null, bool hasCsrfHeader = true) =>
        SendAsync(method ?? HttpMethod.Get, path, hasCsrfHeader);

    /// <summary>The identity provider's auto-submitted form post back to the app.</summary>
    public async Task<HttpResponseMessage> PostFormAsync(Uri url, IReadOnlyDictionary<string, string> fields)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(fields) };
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public void Dispose() => _client.Dispose();

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string pathOrUrl, bool hasCsrfHeader)
    {
        using var request = new HttpRequestMessage(method, new Uri(pathOrUrl, UriKind.RelativeOrAbsolute));
        if (hasCsrfHeader) request.Headers.Add("X-CSRF", "1");
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private sealed class CookieJar(CookieContainer cookies) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var header = cookies.GetCookieHeader(request.RequestUri!);
            if (header.Length > 0) request.Headers.Add("Cookie", header);
            var response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
                foreach (var setCookie in setCookies) cookies.SetCookies(request.RequestUri!, setCookie);
            return response;
        }
    }
}
