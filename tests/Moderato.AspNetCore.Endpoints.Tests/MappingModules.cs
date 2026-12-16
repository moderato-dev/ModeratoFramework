using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary>
/// <c>app.MapModules()</c>: the host mounts every installed module with endpoints under its route prefix: <c>/api/{name}</c>,
/// <c>/api/moderato/{name}</c> for a framework module, or the prefix the host's configuration sets for that module.
/// </summary>
public sealed class MappingModules : IAsyncLifetime
{
    private WebApplication _app = null!;

    public async ValueTask InitializeAsync() => _app = await BankingApi.StartAsync();

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Module_endpoints_live_under_api_and_the_module_name()
    {
        using var client = _app.ClientWith(BankingPermissions.AccountsRead);

        using var response = await client.GetAsync(new Uri("/api/banking/customers/42", UriKind.Relative), TestContext.Current.CancellationToken);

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

        Assert.Equal("/api/customer-care/tickets", Route(tickets));
        Assert.Equal(["CustomerCare"], tickets.Metadata.GetRequiredMetadata<ITagsMetadata>().Tags);
    }

    [Fact]
    public void A_framework_module_lives_under_api_moderato() =>
        Assert.Equal("/api/moderato/platform/dead-letters", Route(Endpoint("ListDeadLetters")));

    [Theory]
    [InlineData("banking", "/api/banking")]
    [InlineData("customerCare", "/api/customer-care")]
    [InlineData("moderatoPlatform", "/api/moderato/platform")]
    [InlineData("moderatoIdentityManagement", "/api/moderato/identity-management")]
    [InlineData("moderator", "/api/moderator")]
    public void The_default_prefix_follows_from_the_module_name(string moduleName, string prefix) =>
        Assert.Equal(prefix, ModuleRoutes.DefaultPrefix(moduleName));

    [Theory]
    [InlineData("/back-office/banking", "/back-office/banking/customers/{customerId}")]
    [InlineData("/back-office/banking/", "/back-office/banking/customers/{customerId}")]
    [InlineData("", "/customers/{customerId}")]
    [InlineData("/", "/customers/{customerId}")]
    public async Task The_host_configuration_overrides_the_prefix_of_one_module(string prefix, string route)
    {
        await using var app = await BankingApi.StartAsync(settings: new() { [ModuleRoutes.ConfigurationKey("banking")] = prefix });

        Assert.Equal(route, Route(Endpoint(app, "GetCustomer")));
        Assert.Equal("/api/customer-care/tickets", Route(Endpoint(app, "ListTickets")));
    }

    [Theory]
    [InlineData(null, "/api/banking/customers/42")]
    [InlineData("/back-office/banking", "/back-office/banking/customers/42")]
    public async Task A_location_from_the_route_name_follows_where_the_host_mounts_the_module(string? prefix, string location)
    {
        await using var app = await BankingApi.StartAsync(settings: new() { [ModuleRoutes.ConfigurationKey("banking")] = prefix });
        using var client = app.ClientWith(BankingPermissions.AccountsOpen);

        using var response = await client.PostAsync(new Uri(location.Replace("/42", "", StringComparison.Ordinal), UriKind.Relative), null, TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.Created);
        Assert.Equal(location, response.Headers.Location?.AbsolutePath);
    }

    [Theory]
    [InlineData("api/banking")]
    [InlineData("/api/{tenant}")]
    [InlineData("/api banking")]
    [InlineData("/api//banking")]
    public async Task A_configured_prefix_that_is_not_a_literal_absolute_path_stops_the_host(string prefix)
    {
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BankingApi.StartAsync(settings: new() { [ModuleRoutes.ConfigurationKey("banking")] = prefix }));

        Assert.Contains(ModuleRoutes.ConfigurationKey("banking"), failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_module_without_endpoints_maps_nothing() =>
        Assert.DoesNotContain(Endpoints(), endpoint => endpoint.RoutePattern.RawText?.Contains("reporting", StringComparison.Ordinal) == true);

    [Fact]
    public async Task A_host_without_modules_yet_maps_nothing()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();

        app.MapModules();

        Assert.Empty(((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints));
    }

    private static string Route(RouteEndpoint endpoint) => "/" + endpoint.RoutePattern.RawText?.TrimStart('/');

    private RouteEndpoint Endpoint(string name) => Endpoint(_app, name);

    private static RouteEndpoint Endpoint(WebApplication app, string name) =>
        Endpoints(app).Single(endpoint => endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == name);

    private IEnumerable<RouteEndpoint> Endpoints() => Endpoints(_app);

    private static IEnumerable<RouteEndpoint> Endpoints(WebApplication app) =>
        app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
}
