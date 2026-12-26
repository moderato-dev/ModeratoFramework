using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modularity;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.AspNetCore.Mcp.Tests;

public sealed class SendingTheUserToTheApp
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/t/acme/w/core/mcp", "http://localhost/t/acme/w/core/payments/7?tab=refund", "Core")]
    [InlineData("/t/acme/mcp", "http://localhost/t/acme/payments/7?tab=refund", null)]
    [InlineData("/mcp", "http://localhost/t/acme/payments/7?tab=refund", null)]
    public async Task The_link_opens_the_page_in_the_tenant_and_unit_of_the_call(
        string address,
        string link,
        string? unit)
    {
        await using var app = await StartAsync(tenants: tenants => tenants.UsePath("/t/{tenant}").UseClaim());

        var answer = await CallAsync(app, $"http://localhost{address}");

        var action = answer.StructuredContent!.Value;
        Assert.Equal(link, action.GetProperty("link").GetString());
        Assert.Equal("Acme", action.GetProperty("tenant").GetString());
        Assert.Equal(unit, action.GetProperty("unit").GetString());
    }

    [Fact]
    public async Task The_answer_says_what_to_do_and_that_nothing_is_done()
    {
        await using var app = await StartAsync();

        var action = (await CallAsync(app, "http://localhost/mcp")).StructuredContent!.Value;

        Assert.False(action.GetProperty("isDone").GetBoolean());
        Assert.Equal("Choose Refund.", action.GetProperty("instruction").GetString());
        Assert.StartsWith(
            "Only a person can do this",
            action.GetProperty("message").GetString(),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://app.example.com/", "https://app.example.com/payments/7?tab=refund")]
    [InlineData("https://{tenant}.example.com", "https://acme.example.com/payments/7?tab=refund")]
    public async Task An_endpoint_with_a_host_of_its_own_links_to_the_address_of_the_app(string address, string link)
    {
        await using var app = await StartAsync(address, host: "mcp.example.com");

        var answer = await CallAsync(app, "http://mcp.example.com/mcp");

        Assert.Equal(link, answer.StructuredContent!.Value.GetProperty("link").GetString());
    }

    [Fact]
    public async Task An_endpoint_with_a_host_of_its_own_and_no_address_of_the_app_makes_no_wrong_link()
    {
        await using var app = await StartAsync(host: "mcp.example.com");

        var answer = await CallAsync(app, "http://mcp.example.com/mcp");

        Assert.True(answer.IsError);
        Assert.Null(answer.StructuredContent);
    }

    private static Task<TestApp> StartAsync(
        string? appAddress = null,
        string? host = null,
        Action<TenantResolutionBuilder>? tenants = null) =>
        TestApp.StartAsync(
            app =>
            {
                var endpoint = app.MapModeratoMcp("/mcp", mcp => mcp.AddModule<RefundsModule>());
                if (host is not null)
                    endpoint.RequireHost(host);
            },
            builder =>
            {
                builder.AddModule<RefundsModule>();
                builder.AddModeratoMcp(mcp => mcp.AppAddress = appAddress);
            },
            tenants);

    private static async Task<CallToolResult> CallAsync(TestApp app, string address)
    {
        await using var client = await app.ConnectAsync(address, [RefundsModule.Refund]);
        return await client.CallToolAsync("refund_payment", cancellationToken: Cancel);
    }
}

internal sealed class RefundsModule : IModule, IModuleWithMcp
{
    public const string Refund = "refunds.refund";

    public string Name => "refunds";

    public void Install(IServiceCollection services, IConfiguration configuration) =>
        services.AddPermissions(Refund);

    public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<RefundTools>();
}

[McpServerToolType]
public sealed class RefundTools(
    AppLinks links
)
{
    [McpServerTool]
    [Authorize(Policy = RefundsModule.Refund)]
    public Task<InAppAction> RefundPayment(CancellationToken cancellationToken) =>
        links.DoInAppAsync("Choose Refund.", "/payments/7?tab=refund", cancellationToken);
}
