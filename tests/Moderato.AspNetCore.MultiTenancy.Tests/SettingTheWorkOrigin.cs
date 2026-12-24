using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;

namespace Moderato.AspNetCore.MultiTenancy.Tests;

public sealed class SettingTheWorkOrigin
{
    [Fact]
    public async Task A_request_without_a_client_is_the_app_itself_over_the_web()
    {
        var origin = await OriginOfAsync();

        Assert.Equal(new WorkOrigin { Application = "tickets", Channel = WorkChannels.Web }, origin);
    }

    [Fact]
    public async Task Without_a_configured_name_the_app_is_the_hosts_application_name()
    {
        await using var app = await TestApp.StartAsync(Map);
        using var client = app.CreateClient();

        var origin = await client.GetFromJsonAsync<WorkOrigin>(
            new Uri("/origin", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.False(string.IsNullOrEmpty(origin!.Application));
    }

    [Fact]
    public async Task A_session_is_the_app_itself_with_the_session_id()
    {
        var origin = await OriginOfAsync(new Claim("sid", "session-1"), new Claim("azp", "tickets-bff"));

        Assert.Equal(
            new WorkOrigin { Application = "tickets", Channel = WorkChannels.Web, SessionId = "session-1" },
            origin);
    }

    [Theory]
    [InlineData("client_id")]
    [InlineData("azp")]
    public async Task A_token_of_a_client_is_that_client_over_the_API(string claimType)
    {
        var origin = await OriginOfAsync(new Claim(claimType, "reporting"));

        Assert.Equal(new WorkOrigin { Application = "reporting", Channel = WorkChannels.Api }, origin);
    }

    [Fact]
    public async Task A_client_the_app_knows_as_mobile_comes_in_over_mobile()
    {
        var origin = await OriginOfAsync(new Claim("client_id", "tickets-app"));

        Assert.Equal(WorkChannels.Mobile, origin.Channel);
    }

    [Theory]
    [InlineData("assistant", WorkChannels.Mcp)]
    [InlineData("tickets-app", WorkChannels.Mobile)]
    public async Task A_token_that_names_its_channel_comes_in_over_it_unless_the_app_knows_better(
        string clientId,
        string channel)
    {
        var origin = await OriginOfAsync(new Claim("client_id", clientId), new Claim("channel", WorkChannels.Mcp));

        Assert.Equal(channel, origin.Channel);
    }

    [Fact]
    public async Task An_endpoint_of_one_channel_decides_the_channel()
    {
        var origin = await OriginOfAsync(
            "/mcp",
            new Claim("client_id", "assistant"),
            new Claim("acting_for", "user-7"));

        Assert.Equal(
            new WorkOrigin { Application = "assistant", Channel = WorkChannels.Mcp, ActingForUserId = "user-7" },
            origin);
    }

    private static Task<WorkOrigin> OriginOfAsync(params Claim[] claims) => OriginOfAsync("/origin", claims);

    private static async Task<WorkOrigin> OriginOfAsync(string path, params Claim[] claims)
    {
        await using var app = await TestApp.StartAsync(Map, services =>
        {
            services.AddSingleton<IStartupFilter>(new SignedIn(claims));
            services.Configure<WorkOriginOptions>(options =>
            {
                options.Application = "tickets";
                options.SessionIdClaimType = "sid";
                options.ChannelClaimType = "channel";
                options.ClientChannels["tickets-app"] = WorkChannels.Mobile;
            });
        });
        using var client = app.CreateClient(userId: null, tenantId: null);
        return (await client.GetFromJsonAsync<WorkOrigin>(
            new Uri(path, UriKind.Relative),
            TestContext.Current.CancellationToken))!;
    }

    private static void Map(WebApplication app)
    {
        app.MapGet("/origin", (ICurrentOrigin origin) => origin.Origin).SkipTenantResolution();
        app.MapGet("/mcp", (ICurrentOrigin origin) => origin.Origin).SkipTenantResolution().WithWorkChannel(
            WorkChannels.Mcp);
    }

    // The test sign-in has no such claims; without a user header it leaves the principal alone.
    private sealed class SignedIn(
        Claim[] claims
    ) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, continuation) =>
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "token"));
                return continuation(context);
            });
            next(app);
        };
    }
}
