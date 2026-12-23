using Microsoft.Extensions.DependencyInjection;
using Moderato.Modularity;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration.Tests.Fixtures;

namespace Moderato.Testing.Integration.Tests;

public sealed class HostingAModuleWithoutAnApp
{
    private const string Acme = TestTenants.Acme;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static ModuleHostBuilder Acmes() => ModuleHostBuilder.For<TestModule>().WithTenants(Acme);

    [Fact]
    public async Task A_module_host_serves_the_module_endpoints_under_its_prefix()
    {
        await using var host = await Acmes().StartAsync(Cancellation);
        using var client = host.CreateAnonymousClient();

        var response = await client.GetAsync(new Uri("/api/test-module/time", UriKind.Relative), Cancellation);

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_module_host_signs_requests_in_as_the_test_user_of_a_tenant()
    {
        await using var host = await Acmes().StartAsync(Cancellation);
        using var client = host.CreateClientAs(user => user.WithId("u1").InTenant(Acme));

        var who = await client.GetStringAsync(new Uri("/api/test-module/who", UriKind.Relative), Cancellation);

        Assert.Equal($"u1@{TestTenants.Acme}", who);
    }

    [Fact]
    public async Task Disposing_a_module_host_stops_its_hosted_services()
    {
        var host = await Acmes().StartAsync(Cancellation);
        var recorder = host.Services.GetRequiredService<StopRecorder>();

        await host.DisposeAsync();

        Assert.True(recorder.IsStopped);
    }

    [Fact]
    public async Task Work_in_a_tenant_runs_with_that_tenant_as_the_tenant_context()
    {
        await using var host = await Acmes().StartAsync(Cancellation);

        var tenant = await host.InTenantAsync(Acme, services =>
            Task.FromResult(services.GetRequiredService<ITenantContext>().TenantId));

        Assert.Equal(TenantId.Parse(Acme, null), tenant);
    }

    [Fact]
    public async Task A_module_host_runs_on_the_fake_clock()
    {
        await using var host = await Acmes().StartAsync(Cancellation);
        var now = new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.Zero);
        host.Time.SetUtcNow(now);
        using var client = host.CreateAnonymousClient();

        Assert.Equal(
            now,
            await client.GetFromJsonAsync<DateTimeOffset>(
                new Uri("/api/test-module/time", UriKind.Relative),
                Cancellation));
    }

    [Fact]
    public async Task A_module_host_refuses_unstubbed_outbound_calls()
    {
        await using var host = await Acmes().StartAsync(Cancellation);
        var clients = host.Services.GetRequiredService<IHttpClientFactory>();

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            clients.CreateClient(TestModule.PartnerClient).GetStringAsync(
                new Uri("ping", UriKind.Relative),
                Cancellation));

        Assert.Contains(TestModule.PartnerClient, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_module_host_fails_at_start_when_the_module_needs_a_service_no_host_gives()
    {
        var failure = await Assert.ThrowsAnyAsync<Exception>(async () =>
            await (await ModuleHostBuilder.For<NeedyModule>().StartAsync(Cancellation)).DisposeAsync());

        Assert.Contains(nameof(IMissingPort), failure.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_subset_host_mounts_each_module_once()
    {
        await using var host = await Acmes().AddModule<OtherTestModule>().StartAsync(Cancellation);
        using var client = host.CreateAnonymousClient();

        Assert.Equal(
            "pong",
            await client.GetStringAsync(new Uri("/api/other-test-module/ping", UriKind.Relative), Cancellation));
        var modules = host.Services.GetRequiredService<IModuleRegistry>().Modules.Select(module => module.Name);
        Assert.Equal(["testModule", "otherTestModule"], modules);
        Assert.Throws<InvalidOperationException>(() => Acmes().AddModule<TestModule>());
    }

    [Fact]
    public async Task Settings_and_services_are_fixed_once_the_host_started()
    {
        var builder = Acmes();
        await using var host = await builder.StartAsync(Cancellation);

        Assert.Throws<InvalidOperationException>(() => builder.WithSetting("Key", "value"));
        Assert.Throws<InvalidOperationException>(() => builder.ConfigureServices(_ => { }));
    }
}
