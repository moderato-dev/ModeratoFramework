using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary><c>app.MapModules()</c>: every installed module with endpoints, under a group the framework derives from its name.</summary>
public sealed class MappingModules : IAsyncLifetime
{
    private WebApplication _app = null!;

    public async ValueTask InitializeAsync() => _app = await BankingApi.StartAsync();

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Module_endpoints_live_under_the_module_name()
    {
        using var client = _app.ClientWith(BankingPermissions.AccountsRead);

        using var response = await client.GetAsync(new Uri("/banking/customers/42", UriKind.Relative), TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public void Module_endpoints_are_tagged_with_the_module() =>
        Assert.Equal(["Banking"], Endpoint("GetCustomer").Metadata.GetRequiredMetadata<ITagsMetadata>().Tags);

    [Fact]
    public void Module_endpoints_know_their_module() =>
        Assert.Equal("banking", Endpoint("GetCustomer").Metadata.GetRequiredMetadata<ModuleEndpointMetadata>().ModuleName);

    [Fact]
    public void A_camel_case_module_name_becomes_a_kebab_case_route_and_a_pascal_case_tag()
    {
        var tickets = Endpoint("ListTickets");

        Assert.Equal("/customer-care/tickets", "/" + tickets.RoutePattern.RawText?.TrimStart('/'));
        Assert.Equal(["CustomerCare"], tickets.Metadata.GetRequiredMetadata<ITagsMetadata>().Tags);
    }

    [Fact]
    public void A_module_without_endpoints_maps_nothing() =>
        Assert.DoesNotContain(Endpoints(), endpoint => endpoint.RoutePattern.RawText?.Contains("reporting", StringComparison.Ordinal) == true);

    [Fact]
    public async Task Mapping_modules_needs_modules()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();

        var exception = Assert.Throws<InvalidOperationException>(() => app.MapModules());

        Assert.Contains("AddModule", exception.Message, StringComparison.Ordinal);
    }

    private RouteEndpoint Endpoint(string name) =>
        Endpoints().Single(endpoint => endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == name);

    private IEnumerable<RouteEndpoint> Endpoints() =>
        _app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
}
