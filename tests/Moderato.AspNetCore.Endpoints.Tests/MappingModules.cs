using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints.Tests.Fixtures;
using Moderato.Modularity;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary>
/// <c>app.MapModules()</c>: the host mounts every installed module with endpoints under its route prefix:
/// <c>/api/{name}</c>, <c>/api/moderato/{name}</c> for a framework module, or the prefix the host's configuration sets
/// for that module.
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

        using var response = await client.GetAsync(
            new Uri("/api/banking/customers/42", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public void Module_endpoints_are_tagged_with_the_module() =>
        Assert.Equal(["Banking"], Endpoint("GetCustomer").Metadata.GetRequiredMetadata<ITagsMetadata>().Tags);

    [Fact]
    public void Module_endpoints_know_their_module() =>
        Assert.Equal(
            "banking",
            Endpoint("GetCustomer").Metadata.GetRequiredMetadata<ModuleEndpointMetadata>().ModuleName);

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
    [InlineData("banking", false, "/api/banking")]
    [InlineData("customerCare", false, "/api/customer-care")]
    [InlineData("hrModule", false, "/api/hr-module")]
    [InlineData("customerCRM", false, "/api/customer-crm")]
    [InlineData("oAuth2Clients", false, "/api/o-auth-2-clients")]
    [InlineData("moderatoPlatform", false, "/api/moderato-platform")]
    [InlineData("audit", true, "/api/moderato/audit")]
    [InlineData("identityManagement", true, "/api/moderato/identity-management")]
    public void The_default_prefix_follows_from_the_module_name_and_the_framework_marker(
        string moduleName,
        bool isFrameworkModule,
        string prefix) =>
        Assert.Equal(prefix, ModuleRoutes.DefaultPrefix(isFrameworkModule
            ? new NamedFrameworkModule(moduleName)
            : new NamedModule(moduleName)));

    [Fact]
    public async Task An_app_module_cannot_take_the_framework_modules_prefix()
    {
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(
            () => StartAsync(new NamedModule("moderato")));

        Assert.Contains(ModuleRoutes.FrameworkPrefix, failure.Message, StringComparison.Ordinal);
        Assert.Contains(ModuleRoutes.ConfigurationKey("moderato"), failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/api/banking")]
    [InlineData("/api/banking/reports")]
    [InlineData("/api")]
    public async Task Two_modules_on_the_same_or_a_nested_prefix_stop_the_host(string prefix)
    {
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BankingApi.StartAsync(settings: new() { [ModuleRoutes.ConfigurationKey("customerCare")] = prefix }));

        Assert.Contains(ModuleRoutes.ConfigurationKey("banking"), failure.Message, StringComparison.Ordinal);
        Assert.Contains(ModuleRoutes.ConfigurationKey("customerCare"), failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/back-office/banking", "/back-office/banking/customers/{customerId}")]
    [InlineData("/back-office/banking/", "/back-office/banking/customers/{customerId}")]
    [InlineData("", "/customers/{customerId}")]
    [InlineData("/", "/customers/{customerId}")]
    public async Task The_host_configuration_overrides_the_prefix_of_one_module(string prefix, string route)
    {
        await using var app = await BankingApi.StartAsync(
            settings: new() { [ModuleRoutes.ConfigurationKey("banking")] = prefix });

        Assert.Equal(route, Route(Endpoint(app, "GetCustomer")));
        Assert.Equal("/api/customer-care/tickets", Route(Endpoint(app, "ListTickets")));
    }

    [Theory]
    [InlineData(null, "/api/banking/customers/42")]
    [InlineData("/back-office/banking", "/back-office/banking/customers/42")]
    public async Task A_location_from_the_route_name_follows_where_the_host_mounts_the_module(
        string? prefix,
        string location)
    {
        await using var app = await BankingApi.StartAsync(
            settings: new() { [ModuleRoutes.ConfigurationKey("banking")] = prefix });
        using var client = app.ClientWith(BankingPermissions.AccountsOpen);

        using var response = await client.PostAsync(
            new Uri(location.Replace("/42", "", StringComparison.Ordinal), UriKind.Relative),
            null,
            TestContext.Current.CancellationToken);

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
        Assert.DoesNotContain(
            Endpoints(),
            endpoint => endpoint.RoutePattern.RawText?.Contains("reporting", StringComparison.Ordinal) == true);

    [Fact]
    public async Task A_host_without_modules_yet_maps_nothing()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();

        app.MapModules();

        Assert.Empty(((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints));
    }

    private static async Task<WebApplication> StartAsync(IModule module)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IModuleRegistry>(new FixedRegistry(module));
        var app = builder.Build();
        app.MapModules();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private sealed class FixedRegistry(
        params IModule[] modules
    ) : IModuleRegistry
    {
        public IReadOnlyList<IModule> Modules => modules;
    }

    private class NamedModule(
        string name
    ) : IModule,
        IModuleWithEndpoints
    {
        public string Name => name;

        public void Install(IServiceCollection services, IConfiguration configuration)
        {
        }

        public void MapEndpoints(IEndpointRouteBuilder app) => app.MapGet("/ping", () => TypedResults.Ok());
    }

    private sealed class NamedFrameworkModule(
        string name
    ) : NamedModule(name),
        IFrameworkModule;

    private static string Route(RouteEndpoint endpoint) => "/" + endpoint.RoutePattern.RawText?.TrimStart('/');

    private RouteEndpoint Endpoint(string name) => Endpoint(_app, name);

    private static RouteEndpoint Endpoint(WebApplication app, string name) =>
        Endpoints(app).Single(endpoint => endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == name);

    private IEnumerable<RouteEndpoint> Endpoints() => Endpoints(_app);

    private static IEnumerable<RouteEndpoint> Endpoints(WebApplication app) =>
        app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
}
