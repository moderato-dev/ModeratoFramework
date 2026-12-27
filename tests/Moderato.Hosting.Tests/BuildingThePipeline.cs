using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.Hosting.Tests;

/// <summary>
/// <c>UseModerato()</c> builds the pipeline in its order for what the host registered: <c>AddModeratoDefaults</c> and
/// one line per capability (<c>AddModeratoMultiTenancy</c>, a sign-in package, <c>AddModeratoBearer</c>).
/// </summary>
public sealed class BuildingThePipeline
{
    [Fact]
    public async Task Modules_are_mounted_under_their_prefix()
    {
        await using var app = await TestHost.StartAsync(builder => builder.Services.AddModeratoTestAuthentication());

        using var response = await app.Client().GetAsync(
            new Uri("/api/shop/culture", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_request_culture_is_one_of_the_cultures_of_the_defaults()
    {
        await using var app = await TestHost.StartAsync(builder => builder.Services.AddModeratoTestAuthentication());
        using var client = app.Client();
        client.DefaultRequestHeaders.AcceptLanguage.Add(new StringWithQualityHeaderValue("nl"));

        Assert.Equal(
            "nl",
            await client.GetFromJsonAsync<string>(
                new Uri("/api/shop/culture", UriKind.Relative),
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_unknown_culture_falls_back_to_the_first_culture()
    {
        await using var app = await TestHost.StartAsync(builder => builder.Services.AddModeratoTestAuthentication());
        using var client = app.Client();
        client.DefaultRequestHeaders.AcceptLanguage.Add(new StringWithQualityHeaderValue("de"));

        Assert.Equal(
            "en",
            await client.GetFromJsonAsync<string>(
                new Uri("/api/shop/culture", UriKind.Relative),
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_anonymous_request_to_a_protected_endpoint_is_a_401_problem()
    {
        await using var app = await TestHost.StartAsync(builder => builder.Services.AddModeratoTestAuthentication());

        using var response = await app.Client().GetAsync(
            new Uri("/api/shop/me", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task With_multi_tenancy_a_signed_in_user_without_a_tenant_is_refused()
    {
        await using var app = await TestHost.StartAsync(builder =>
        {
            builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
            builder.Services.AddModeratoTestAuthentication();
        });

        using var response = await app.Client(userId: "ann").GetAsync(
            new Uri("/api/shop/me", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, TenancyProblemCodes.TenantRequired);
    }

    [Fact]
    public async Task With_multi_tenancy_a_user_of_a_known_tenant_passes()
    {
        await using var app = await TestHost.StartAsync(builder =>
        {
            builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
            builder.Services.AddModeratoTestAuthentication();
        });

        using var response = await app.Client(userId: "ann", tenantId: TestTenants.Acme).GetAsync(
            new Uri("/api/shop/me", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Without_multi_tenancy_no_tenant_is_resolved()
    {
        await using var app = await TestHost.StartAsync(builder => builder.Services.AddModeratoTestAuthentication());

        using var response = await app.Client(userId: "ann").GetAsync(
            new Uri("/api/shop/me", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_sign_in_pipeline_runs_right_after_authentication()
    {
        await using var app = await TestHost.StartAsync(builder =>
        {
            builder.Services.AddModeratoTestAuthentication();
            builder.Services.AddSingleton<ISignInPipeline, MarkingSignInPipeline>();
        });

        using var response = await app.Client(userId: "ann").GetAsync(
            new Uri("/api/shop/me", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal("ann", Assert.Single(response.Headers.GetValues(MarkingSignInPipeline.SignedInHeader)));
    }

    [Fact]
    public async Task The_sign_in_pipeline_maps_its_endpoints_and_groups_the_module_endpoints()
    {
        await using var app = await TestHost.StartAsync(builder =>
        {
            builder.Services.AddModeratoTestAuthentication();
            builder.Services.AddSingleton<ISignInPipeline, MarkingSignInPipeline>();
        });

        Assert.NotNull(app.Endpoint("SignIn"));
        Assert.NotNull(app.Endpoint("Me").Metadata.GetMetadata<MarkingSignInPipeline.GroupMarker>());
    }

    [Fact]
    public async Task Without_a_sign_in_pipeline_the_modules_are_mounted_on_the_app()
    {
        await using var app = await TestHost.StartAsync(builder => builder.Services.AddModeratoTestAuthentication());

        Assert.Null(app.Endpoint("Me").Metadata.GetMetadata<MarkingSignInPipeline.GroupMarker>());
    }

    [Fact]
    public async Task The_middleware_before_authentication_sees_no_user_yet()
    {
        bool? signedIn = null;
        await using var app = await TestHost.StartAsync(
            builder => builder.Services.AddModeratoTestAuthentication(),
            beforeAuthentication: app => app.Use(next => context =>
            {
                signedIn = context.User.Identity?.IsAuthenticated == true;
                return next(context);
            }));

        using var response = await app.Client(userId: "ann").GetAsync(
            new Uri("/api/shop/me", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.False(signedIn);
    }

    [Fact]
    public async Task AddModeratoBearer_makes_bearer_tokens_the_default_scheme()
    {
        await using var app = await TestHost.StartAsync(builder => builder.AddModeratoBearer());

        var scheme = await app.Services.GetRequiredService<IAuthenticationSchemeProvider>()
            .GetDefaultAuthenticateSchemeAsync();

        Assert.Equal(JwtBearerDefaults.AuthenticationScheme, scheme?.Name);
    }

    [Fact]
    public async Task Health_endpoints_and_the_OpenAPI_document_are_mapped()
    {
        await using var app = await TestHost.StartAsync(builder => builder.Services.AddModeratoTestAuthentication());
        using var client = app.Client();

        using var health = await client.GetAsync(
            new Uri("/health/live", UriKind.Relative),
            TestContext.Current.CancellationToken);
        using var document = await client.GetAsync(
            new Uri("/openapi/v1.json", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await health.AssertStatusAsync(HttpStatusCode.OK);
        await document.AssertStatusAsync(HttpStatusCode.OK);
    }

#pragma warning disable CA1812 // Instantiated by the container.
    private sealed class MarkingSignInPipeline : ISignInPipeline
    {
        public const string SignedInHeader = "X-Signed-In";

        public void UseAfterAuthentication(IApplicationBuilder app) => app.Use(next => context =>
        {
            if (context.User.Identity?.IsAuthenticated == true)
                context.Response.Headers[SignedInHeader] = context.User.Identity.Name;
            return next(context);
        });

        public IEndpointRouteBuilder MapEndpoints(IEndpointRouteBuilder app)
        {
            app.MapGet("/sign-in", () => TypedResults.Ok()).WithName("SignIn");
            return app.MapGroup("").WithMetadata(new GroupMarker());
        }

        public sealed class GroupMarker;
    }
#pragma warning restore CA1812
}
