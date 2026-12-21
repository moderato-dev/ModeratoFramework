using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.Tests;

public sealed class TheConfiguredTenantCatalog
{
    private static ServiceProvider Build(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        return new ServiceCollection().AddModeratoMultiTenancy(configuration).BuildServiceProvider(
            validateScopes: true);
    }

    private static readonly (string, string)[] TwoTenants =
    [
        ("Moderato:MultiTenancy:Tenants:0:Id", "globex"),
        ("Moderato:MultiTenancy:Tenants:0:Name", "Globex"),
        ("Moderato:MultiTenancy:Tenants:1:Id", "acme"),
        ("Moderato:MultiTenancy:Tenants:1:Name", "Acme"),
    ];

    // What the host runs on start for ValidateOnStart.
    private static async Task StartAsync(ServiceProvider provider) =>
        await provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(
            TestContext.Current.CancellationToken);

    private static async Task<OptionsValidationException> StartFailureAsync(params (string, string)[] settings)
    {
        using var provider = Build(settings);
        return await Assert.ThrowsAsync<OptionsValidationException>(() => StartAsync(provider));
    }

    [Fact]
    public async Task Lists_the_configured_tenants_ordered_by_id()
    {
        using var provider = Build(TwoTenants);

        var tenants = await provider.GetRequiredService<ITenantCatalog>().GetAllAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(
            [new TenantInfo(TenantId.From("acme"), "Acme"), new TenantInfo(TenantId.From("globex"), "Globex")],
            tenants);
    }

    [Fact]
    public async Task Finds_a_configured_tenant()
    {
        using var provider = Build(TwoTenants);

        var tenant = await provider.GetRequiredService<ITenantCatalog>().FindAsync(
            TenantId.From("acme"),
            TestContext.Current.CancellationToken);

        Assert.Equal(new TenantInfo(TenantId.From("acme"), "Acme"), tenant);
    }

    [Fact]
    public async Task Finds_no_unknown_tenant()
    {
        using var provider = Build(TwoTenants);

        var tenant = await provider.GetRequiredService<ITenantCatalog>().FindAsync(
            TenantId.From("initech"),
            TestContext.Current.CancellationToken);

        Assert.Null(tenant);
    }

    [Fact]
    public async Task Starts_with_valid_tenants()
    {
        using var provider = Build(TwoTenants);

        await StartAsync(provider);
    }

    [Fact]
    public async Task Fails_on_start_without_tenants() =>
        Assert.Contains(
            "Moderato:MultiTenancy: Tenants",
            (await StartFailureAsync()).Message,
            StringComparison.Ordinal);

    [Fact]
    public async Task Fails_on_start_with_an_invalid_tenant_id() =>
        Assert.Contains("Tenants[0].Id", (await StartFailureAsync(
            ("Moderato:MultiTenancy:Tenants:0:Id", "Acme Corp"),
            ("Moderato:MultiTenancy:Tenants:0:Name", "Acme"))).Message, StringComparison.Ordinal);

    [Fact]
    public async Task Fails_on_start_with_a_tenant_without_a_name() =>
        Assert.Contains(
            "Tenants[0].Name",
            (await StartFailureAsync(("Moderato:MultiTenancy:Tenants:0:Id", "acme"))).Message,
            StringComparison.Ordinal);

    [Fact]
    public async Task Fails_on_start_with_a_duplicate_tenant_id() =>
        Assert.Contains("'acme' is configured more than once", (await StartFailureAsync(
            ("Moderato:MultiTenancy:Tenants:0:Id", "acme"),
            ("Moderato:MultiTenancy:Tenants:0:Name", "Acme"),
            ("Moderato:MultiTenancy:Tenants:1:Id", "acme"),
            ("Moderato:MultiTenancy:Tenants:1:Name", "Acme again"))).Message, StringComparison.Ordinal);

    [Fact]
    public void Is_not_registered_without_configuration()
    {
        using var provider = new ServiceCollection().AddModeratoMultiTenancy().BuildServiceProvider();

        Assert.Null(provider.GetService<ITenantCatalog>());
    }
}
