using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary>
/// Permission = policy: a module declares its permissions, each becomes a policy requiring a <c>permission</c> claim.
/// </summary>
public sealed class RequiringPermissions
{
    private static readonly Uri Customer = new("/api/banking/customers/42", UriKind.Relative);

    [Fact]
    public async Task Each_declared_permission_is_a_policy()
    {
        await using var app = await BankingApi.StartAsync();
        var authorization = app.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;

        Assert.All(BankingPermissions.All, permission => Assert.NotNull(authorization.GetPolicy(permission)));
    }

    [Fact]
    public void A_worker_host_without_http_installs_a_module_with_permissions()
    {
        // The module's core runs in every host (ADR-0044): its permissions must not need the HTTP edge's services.
        var builder = Microsoft.Extensions.Hosting.Host.CreateEmptyApplicationBuilder(new());
        builder.ConfigureContainer(
            new DefaultServiceProviderFactory(
                new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }));
        builder.Services.AddPermissions(BankingPermissions.All);

        using var host = builder.Build();

        Assert.NotNull(
            host.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value.GetPolicy(
                BankingPermissions.AccountsRead));
    }

    [Fact]
    public async Task A_user_with_the_permission_is_allowed()
    {
        await using var app = await BankingApi.StartAsync();
        using var client = app.ClientWith(BankingPermissions.AccountsRead);

        using var response = await client.GetAsync(Customer, TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_user_with_other_permissions_is_forbidden()
    {
        await using var app = await BankingApi.StartAsync();
        using var client = app.ClientWith(BankingPermissions.AccountsOpen);

        using var response = await client.GetAsync(Customer, TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_anonymous_caller_is_unauthorized()
    {
        await using var app = await BankingApi.StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(Customer, TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_claim_type_is_configurable()
    {
        await using var app = await BankingApi.StartAsync(services => services
            .Configure<PermissionOptions>(options => options.ClaimType = "scp")
            .Configure<TestAuthenticationOptions>(
                TestAuthentication.SchemeName,
                options => options.PermissionClaimType = "scp"));
        using var client = app.ClientWith(BankingPermissions.AccountsRead);

        using var response = await client.GetAsync(Customer, TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(BankingPermissions.AccountsRead)]
    [InlineData(BankingPermissions.AccountsOpen)]
    public async Task An_endpoint_that_accepts_any_of_several_permissions_allows_a_user_with_one_of_them(
        string permission)
    {
        await using var app = await BankingApi.StartAsync(map: MapStatement);
        using var client = app.ClientWith(permission);

        using var response = await client.GetAsync(Statement, TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_endpoint_that_accepts_any_of_several_permissions_forbids_a_user_with_none_of_them()
    {
        await using var app = await BankingApi.StartAsync(map: MapStatement);
        using var client = app.ClientWith("reports.read");

        using var response = await client.GetAsync(Statement, TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_endpoint_that_accepts_any_of_several_permissions_refuses_an_anonymous_caller()
    {
        await using var app = await BankingApi.StartAsync(map: MapStatement);
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(Statement, TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Any_of_several_permissions_reads_the_configured_claim_type()
    {
        await using var app = await BankingApi.StartAsync(
            services => services
                .Configure<PermissionOptions>(options => options.ClaimType = "scp")
                .Configure<TestAuthenticationOptions>(
                    TestAuthentication.SchemeName,
                    options => options.PermissionClaimType = "scp"),
            MapStatement);
        using var client = app.ClientWith(BankingPermissions.AccountsOpen);

        using var response = await client.GetAsync(Statement, TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public void Any_of_no_permissions_is_refused() =>
        Assert.Throws<ArgumentException>(() => new ConventionBuilderStub().RequireAnyPermission());

    private static readonly Uri Statement = new("/statement", UriKind.Relative);

    private static void MapStatement(WebApplication app) =>
        app.MapGet("/statement", () => TypedResults.Ok()).RequireAnyPermission(
            BankingPermissions.AccountsRead,
            BankingPermissions.AccountsOpen);

    private sealed class ConventionBuilderStub : IEndpointConventionBuilder
    {
        public void Add(Action<EndpointBuilder> convention)
        {
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void A_permission_needs_a_name(string permission) =>
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddPermissions(permission));

    [Fact]
    public void Two_modules_may_declare_the_same_permission()
    {
        var services = new ServiceCollection().AddPermissions("reports.read").AddPermissions(
            "reports.read",
            "reports.export");
        using var provider = services.BuildServiceProvider();

        var authorization = provider.GetRequiredService<IOptions<AuthorizationOptions>>().Value;

        Assert.NotNull(authorization.GetPolicy("reports.export"));
        Assert.Equal(
            ["reports.read", "reports.export"],
            provider.GetRequiredService<IOptions<PermissionOptions>>().Value.Permissions);
    }
}
