using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using Moderato.AspNetCore.Endpoints.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary>
/// <c>IEndpoint</c>: one class per use case maps itself; the module lists them explicitly with <c>Map&lt;T&gt;()</c>.
/// </summary>
public sealed class MappingEndpoints
{
    [Fact]
    public async Task An_endpoint_maps_itself_on_the_builder_it_is_given()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        await using var app = builder.Build();
        app.MapGroup("/ping").Map<PingEndpoint>().Map<PongEndpoint>();
        await app.StartAsync(TestContext.Current.CancellationToken);
        using var client = app.GetTestClient();

        using var ping = await client.GetAsync(
            new Uri("/ping/ping", UriKind.Relative),
            TestContext.Current.CancellationToken);
        using var pong = await client.GetAsync(
            new Uri("/ping/pong", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await ping.AssertStatusAsync(HttpStatusCode.OK);
        await pong.AssertStatusAsync(HttpStatusCode.OK);
    }
}
