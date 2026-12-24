using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Localization;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.MultiTenancy.Tests;

/// <summary>
/// <c>AddModeratoTenantResolution()</c> registers the translations of its problems (en, nl, fr, de): with Moderato
/// Problem Details they get the shape of a business error, in the culture known when tenant resolution answers.
/// </summary>
public sealed class TranslatingProblems
{
    [Fact]
    public async Task Translates_an_unknown_tenant_in_the_request_language()
    {
        await using var app = await StartAsync(isModeratoProblemDetails: true);

        using var response = await GetAsync(app, tenantId: TestTenants.Initech);

        var problem = await response.AssertProblemAsync(HttpStatusCode.NotFound, TenancyProblemCodes.TenantUnknown);
        Assert.Equal("De tenant van dit verzoek is onbekend.", problem.Detail);
        Assert.Equal(TenancyProblemCodes.TenantUnknown, problem.Extensions["messageKey"]?.ToString());
    }

    [Fact]
    public async Task Leaves_the_problem_as_written_without_Moderato_problem_details()
    {
        await using var app = await StartAsync(isModeratoProblemDetails: false);

        using var response = await GetAsync(app, tenantId: TestTenants.Initech);

        var problem = await response.AssertProblemAsync(HttpStatusCode.NotFound, TenancyProblemCodes.TenantUnknown);
        Assert.Equal("The tenant of this request is not known.", problem.Detail);
        Assert.False(problem.Extensions.ContainsKey("messageKey"));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("nl")]
    [InlineData("fr")]
    [InlineData("de")]
    public void Translates_an_invalid_tenant_slug_error(string culture)
    {
        var services = new ServiceCollection();
        services.AddModeratoProblemDetails();
        services.AddSingleton<ITenantCatalog>(new NoTenants());
        services.AddModeratoTenantResolution(tenants => tenants.UseClaim());
        using var provider = services.BuildServiceProvider();

        var localized = provider.GetRequiredService<DomainErrorLocalizer>()
            .Localize(new InvalidTenantSlugError(), CultureInfo.GetCultureInfo(culture));

        Assert.False(localized.IsResourceNotFound);
    }

    private static async Task<WebApplication> StartAsync(bool isModeratoProblemDetails)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        if (isModeratoProblemDetails)
            builder.Services.AddModeratoProblemDetails();
        else
            builder.Services.AddProblemDetails();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddSingleton<ITenantCatalog>(new NoTenants());
        builder.Services.AddModeratoCurrentUser();
        builder.Services.AddModeratoTenantResolution(tenants => tenants.UseClaim());

        var app = builder.Build();
        app.UseRequestLocalization(
            options => options.SetDefaultCulture("en").AddSupportedCultures("en", "nl").AddSupportedUICultures(
                "en",
                "nl"));
        app.UseAuthentication();
        app.UseModeratoCurrentUser();
        app.UseModeratoTenantResolution();
        app.MapGet("/accounts", () => TypedResults.Ok());
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static async Task<HttpResponseMessage> GetAsync(WebApplication app, string tenantId)
    {
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/accounts", UriKind.Relative));
        request.Headers.Add(TestAuthenticationHeaders.UserId, "user-1");
        request.Headers.Add(TestAuthenticationHeaders.TenantId, tenantId);
        request.Headers.AcceptLanguage.ParseAdd("nl");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private sealed class NoTenants : ITenantCatalog
    {
        public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TenantInfo>>([]);

        public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
            Task.FromResult<TenantInfo?>(null);
    }
}
