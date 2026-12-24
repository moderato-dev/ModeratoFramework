using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.ServiceDefaults.Tests;

public sealed class ProtectingResponsesAndRequests
{
    private static void Map(IEndpointRouteBuilder routes)
    {
        routes.MapGet("/ping", () => TypedResults.Ok("pong"));
        routes.MapGet("/own-policy", (HttpContext context) =>
        {
            context.Response.Headers["Referrer-Policy"] = "same-origin";
            return TypedResults.Ok();
        });
        routes.MapPost("/echo", async (HttpContext context) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            return TypedResults.Ok((await reader.ReadToEndAsync(context.RequestAborted)).Length);
        });
        routes.MapPost("/upload", async (HttpContext context) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            return TypedResults.Ok((await reader.ReadToEndAsync(context.RequestAborted)).Length);
        }).WithMaxRequestBodySize(10_000);
        routes.MapPost(
            "/native-upload",
            [RequestSizeLimit(10_000)] async (HttpContext context) =>
            {
                using var reader = new StreamReader(context.Request.Body);
                return TypedResults.Ok((await reader.ReadToEndAsync(context.RequestAborted)).Length);
            });
        routes.MapGet("/slow", async (HttpContext context) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted);
            return TypedResults.Ok();
        });
        routes.MapGet(
            "/index.html",
            () => TypedResults.Content(
                "<!DOCTYPE html><script type=\"module\" src=\"/assets/index.js\"></script>",
                "text/html; charset=utf-8"));
        routes.MapGet("/login-check", () => TypedResults.Ok()).RequireRateLimiting(ModeratoPolicies.StrictRateLimit);
    }

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string path, string? origin = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        if (origin is not null)
            request.Headers.Add("Origin", origin);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Every_response_carries_the_security_headers()
    {
        await using var host = await TestHost.StartAsync(Map);

        using var response = await GetAsync(host.CreateClient(), "/ping");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains(
            "frame-ancestors 'none'",
            response.Headers.GetValues("Content-Security-Policy").Single(),
            StringComparison.Ordinal);
        Assert.Contains(
            "camera=()",
            response.Headers.GetValues("Permissions-Policy").Single(),
            StringComparison.Ordinal);
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    public async Task Error_responses_carry_them_too()
    {
        await using var host = await TestHost.StartAsync(Map);

        using var response = await GetAsync(host.CreateClient(), "/missing");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Content-Type-Options"));
    }

    [Fact]
    public async Task A_header_an_endpoint_set_itself_is_kept()
    {
        await using var host = await TestHost.StartAsync(Map);

        using var response = await GetAsync(host.CreateClient(), "/own-policy");

        Assert.Equal("same-origin", response.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    public async Task The_policies_can_be_changed_by_options()
    {
        await using var host = await TestHost.StartAsync(
            Map,
            options => options.SecurityHeaders.ContentSecurityPolicy = "default-src 'self'");

        using var response = await GetAsync(host.CreateClient(), "/ping");

        Assert.Equal("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task An_API_response_gets_the_strict_policy_that_allows_no_content()
    {
        await using var host = await TestHost.StartAsync(Map);

        using var response = await GetAsync(host.CreateClient(), "/ping");

        Assert.Equal(
            "default-src 'none'; frame-ancestors 'none'",
            response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task An_HTML_page_the_host_serves_gets_a_policy_that_loads_its_own_scripts_styles_and_API_calls()
    {
        await using var host = await TestHost.StartAsync(Map);

        using var response = await GetAsync(host.CreateClient(), "/index.html");

        var policy = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("script-src 'self'", policy, StringComparison.Ordinal);
        Assert.Contains("style-src 'self'", policy, StringComparison.Ordinal);
        Assert.Contains("connect-src 'self'", policy, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", policy, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-eval", policy, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_policy_of_HTML_pages_can_be_changed_by_options()
    {
        await using var host = await TestHost.StartAsync(
            Map,
            options => options.SecurityHeaders.HtmlContentSecurityPolicy = "default-src 'self'");

        using var page = await GetAsync(host.CreateClient(), "/index.html");
        using var api = await GetAsync(host.CreateClient(), "/ping");

        Assert.Equal("default-src 'self'", page.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal(
            "default-src 'none'; frame-ancestors 'none'",
            api.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task HSTS_is_sent_over_HTTPS_outside_Development()
    {
        await using var host = await TestHost.StartAsync(Map);

        using var response = await GetAsync(host.CreateClient("https://localhost"), "/ping");

        Assert.Equal(
            "max-age=31536000; includeSubDomains",
            response.Headers.GetValues("Strict-Transport-Security").Single());
    }

    [Fact]
    public async Task HSTS_is_not_sent_over_plain_HTTP()
    {
        await using var host = await TestHost.StartAsync(Map);

        using var response = await GetAsync(host.CreateClient("http://localhost"), "/ping");

        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task HSTS_is_not_sent_in_Development()
    {
        await using var host = await TestHost.StartAsync(Map, environment: "Development");

        using var response = await GetAsync(host.CreateClient("https://localhost"), "/ping");

        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task A_configured_origin_may_read_the_response()
    {
        await using var host = await TestHost.StartAsync(
            Map,
            options => options.Cors.AllowedOrigins = ["https://app.example.com"]);

        using var response = await GetAsync(host.CreateClient(), "/ping", origin: "https://app.example.com");

        Assert.Equal("https://app.example.com", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task Another_origin_gets_no_CORS_headers()
    {
        await using var host = await TestHost.StartAsync(
            Map,
            options => options.Cors.AllowedOrigins = ["https://app.example.com"]);

        using var response = await GetAsync(host.CreateClient(), "/ping", origin: "https://evil.example.com");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Without_configured_origins_no_origin_is_allowed()
    {
        await using var host = await TestHost.StartAsync(Map);

        using var response = await GetAsync(host.CreateClient(), "/ping", origin: "https://app.example.com");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task A_body_over_the_limit_is_refused_with_413()
    {
        await using var host = await TestHost.StartAsync(Map, options => options.Limits.MaxRequestBodySize = 100);
        using var content = new StringContent(new string('x', 101));

        using var response = await host.CreateClient().PostAsync(
            new Uri("/echo", UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task A_body_within_the_limit_is_read()
    {
        await using var host = await TestHost.StartAsync(Map, options => options.Limits.MaxRequestBodySize = 100);
        using var content = new StringContent(new string('x', 100));

        using var response = await host.CreateClient().PostAsync(
            new Uri("/echo", UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/upload")]
    [InlineData("/native-upload")]
    public async Task An_endpoint_can_relax_the_body_limit_for_uploads(string path)
    {
        await using var host = await TestHost.StartAsync(Map, options => options.Limits.MaxRequestBodySize = 100);
        using var content = new StringContent(new string('x', 5_000));

        using var response = await host.CreateClient().PostAsync(
            new Uri(path, UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_request_that_runs_too_long_is_cancelled_with_504()
    {
        // The timeout middleware runs on the real clock; the shortest allowed timeout keeps this test fast.
        await using var host = await TestHost.StartAsync(
            Map,
            options => options.Limits.RequestTimeout = TimeSpan.FromMilliseconds(100));

        using var response = await GetAsync(host.CreateClient(), "/slow");

        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
    }

    [Fact]
    public async Task Requests_over_the_rate_limit_get_429_with_Retry_After()
    {
        await using var host = await TestHost.StartAsync(Map, options => options.RateLimiting.PermitLimit = 2);
        var client = host.CreateClient();

        using var first = await GetAsync(client, "/ping");
        using var second = await GetAsync(client, "/ping");
        using var third = await GetAsync(client, "/ping");

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.True(third.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task Requests_that_match_no_endpoint_such_as_the_frontend_files_do_not_count_against_the_rate_limit()
    {
        await using var host = await TestHost.StartAsync(Map, options => options.RateLimiting.PermitLimit = 1);
        var client = host.CreateClient();

        // One page load fetches many built files; they are cheap and come before sign-in, so they share the IP's budget
        // (#304).
        var files = new List<HttpResponseMessage>();
        for (var i = 0; i < 5; i++)
            files.Add(await GetAsync(client, $"/assets/chunk-{i}.js"));
        using var api = await GetAsync(client, "/ping");

        Assert.All(files, file => Assert.NotEqual(HttpStatusCode.TooManyRequests, file.StatusCode));
        Assert.Equal(HttpStatusCode.OK, api.StatusCode);
        files.ForEach(file => file.Dispose());
    }

    [Fact]
    public async Task The_strict_policy_limits_an_endpoint_harder_than_the_default()
    {
        await using var host = await TestHost.StartAsync(Map, options => options.RateLimiting.StrictPermitLimit = 1);
        var client = host.CreateClient();

        using var first = await GetAsync(client, "/login-check");
        using var second = await GetAsync(client, "/login-check");
        using var other = await GetAsync(client, "/ping");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    [Fact]
    public async Task A_body_over_the_limit_gets_a_Problem_Details_body_when_the_host_writes_problems()
    {
        await using var host = await TestHost.StartAsync(
            Map,
            options => options.Limits.MaxRequestBodySize = 100,
            WithProblemDetails);
        using var content = new StringContent(new string('x', 101));

        using var response = await host.CreateClient().PostAsync(
            new Uri("/echo", UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);

        await AssertProblemAsync(response, HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task A_request_over_the_rate_limit_gets_a_Problem_Details_body_when_the_host_writes_problems()
    {
        await using var host = await TestHost.StartAsync(
            Map,
            options => options.RateLimiting.PermitLimit = 1,
            WithProblemDetails);
        var client = host.CreateClient();

        using var first = await GetAsync(client, "/ping");
        using var second = await GetAsync(client, "/ping");

        await AssertProblemAsync(second, HttpStatusCode.TooManyRequests);
        Assert.True(second.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task A_request_that_runs_too_long_gets_a_Problem_Details_body_when_the_host_writes_problems()
    {
        await using var host = await TestHost.StartAsync(
            Map,
            options => options.Limits.RequestTimeout = TimeSpan.FromMilliseconds(100),
            WithProblemDetails);

        using var response = await GetAsync(host.CreateClient(), "/slow");

        await AssertProblemAsync(response, HttpStatusCode.GatewayTimeout);
    }

    private static void WithProblemDetails(WebApplicationBuilder builder) => builder.Services.AddProblemDetails();

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = System.Text.Json.JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal((int)status, body.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(body.RootElement.GetProperty("title").GetString()));
    }

    [Fact]
    public async Task Rate_limiting_can_be_switched_off_behind_a_gateway()
    {
        await using var host = await TestHost.StartAsync(Map, options =>
        {
            options.RateLimiting.IsEnabled = false;
            options.RateLimiting.PermitLimit = 1;
        });
        var client = host.CreateClient();

        using var first = await GetAsync(client, "/ping");
        using var second = await GetAsync(client, "/ping");

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }
}
