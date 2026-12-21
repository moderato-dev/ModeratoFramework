using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ProblemDetails.Tests;

/// <summary>Statuses ASP.NET Core answers without a body (status code pages) are Problem Details too.</summary>
public sealed class AnsweringWithoutABody : IAsyncLifetime
{
    private const string ReadAccounts = "accounts.read";

    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync(
            app => app.MapGet("/banking/accounts", () => TypedResults.Ok()).RequireAuthorization(ReadAccounts),
            environment: "Testing",
            services: services => services
                .AddModeratoTestAuthentication()
                .AddAuthorization(
                    options => options.AddPolicy(
                        ReadAccounts,
                        policy => policy.RequireClaim("permission", ReadAccounts))),
            pipeline: app => app.UseAuthentication().UseAuthorization());
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Anonymous_caller_gets_a_401_problem()
    {
        using var response = await _client.GetAsync(
            new Uri("/banking/accounts", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Caller_without_the_permission_gets_a_403_problem()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/banking/accounts", UriKind.Relative));
        request.Headers.Add(TestAuthenticationHeaders.UserId, "u1");

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Unknown_route_gets_a_404_problem()
    {
        using var response = await _client.GetAsync(
            new Uri("/banking/nothing-here", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Wrong_method_gets_a_405_problem()
    {
        using var response = await _client.DeleteAsync(
            new Uri("/banking/customers/1/accounts", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task Unsupported_content_type_gets_a_415_problem()
    {
        using var content = new StringContent("name=Holiday", Encoding.UTF8, "text/plain");

        using var response = await _client.PostAsync(
            new Uri("/banking/customers/1/accounts", UriKind.Relative),
            content,
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.UnsupportedMediaType);
    }
}
