using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Jobs.Hangfire.Tests;

/// <summary>The Hangfire dashboard of the job adapter: never open, always behind an authorization policy.</summary>
public sealed class MappingTheDashboard
{
    [Fact]
    public async Task Protects_the_dashboard_with_the_given_authorization_policy()
    {
        await using var app = CreateApp();

        app.MapModeratoJobsDashboard("ops.jobs");

        var endpoint = Assert.Single(
            ((IEndpointRouteBuilder)app).DataSources.SelectMany(s => s.Endpoints).OfType<RouteEndpoint>());
        Assert.Equal("/hangfire/{**path}", endpoint.RoutePattern.RawText);
        Assert.Equal("ops.jobs", Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy);
    }

    [Fact]
    public async Task Maps_the_dashboard_at_the_given_path()
    {
        await using var app = CreateApp();

        app.MapModeratoJobsDashboard("ops.jobs", "/ops/jobs");

        var endpoint = Assert.Single(
            ((IEndpointRouteBuilder)app).DataSources.SelectMany(s => s.Endpoints).OfType<RouteEndpoint>());
        Assert.Equal("/ops/jobs/{**path}", endpoint.RoutePattern.RawText);
    }

    [Fact]
    public async Task Refuses_to_map_the_dashboard_without_a_policy()
    {
        await using var app = CreateApp();

        Assert.Throws<ArgumentException>(() => app.MapModeratoJobsDashboard(" "));
    }

    private static WebApplication CreateApp()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration[
            "ConnectionStrings:Jobs"] = "Server=localhost,1433;Database=jobs;User "
                + "ID=sa;Password=unused;TrustServerCertificate=True";
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoJobs(j => j.UseHangfire("Jobs", o => o.IsServerEnabled = false));
        return builder.Build();
    }
}
