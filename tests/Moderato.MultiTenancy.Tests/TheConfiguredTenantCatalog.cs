using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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

    private static readonly TenantInfo Acme = new(
        TenantId.Parse(TestTenants.Acme, null),
        TenantSlug.From("acme"),
        "Acme Corp");

    private static readonly TenantInfo Globex = new(
        TenantId.Parse(TestTenants.Globex, null),
        TenantSlug.From("globex"),
        "Globex");

    private static readonly (string, string)[] TwoTenants =
        [.. Tenant(0, TestTenants.Globex, "globex", "Globex"), .. Tenant(1, TestTenants.Acme, "acme", "Acme Corp")];

    // A null value is left out of the settings.
    private static (string, string)[] Tenant(int index, string? id, string? slug, string? name) =>
        [
            .. new[] { ("Id", id), ("Slug", slug), ("Name", name) }
                .Where(setting => setting.Item2 is not null)
                .Select(setting => ($"Moderato:MultiTenancy:Tenants:{index}:{setting.Item1}", setting.Item2!))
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

        Assert.Equal([Acme, Globex], tenants);
    }

    [Fact]
    public async Task Finds_a_configured_tenant()
    {
        using var provider = Build(TwoTenants);

        var tenant = await provider.GetRequiredService<ITenantCatalog>().FindAsync(
            Acme.Id,
            TestContext.Current.CancellationToken);

        Assert.Equal(Acme, tenant);
    }

    [Fact]
    public async Task Finds_no_unknown_tenant()
    {
        using var provider = Build(TwoTenants);

        var tenant = await provider.GetRequiredService<ITenantCatalog>().FindAsync(
            TenantId.Parse(TestTenants.Initech, null),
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
            "Moderato:MultiTenancy:Tenants is empty",
            (await StartFailureAsync()).Message,
            StringComparison.Ordinal);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("acme")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Fails_on_start_with_a_tenant_without_a_guid_as_id(string? id) =>
        Assert.Contains(
            $"Moderato:MultiTenancy:Tenants:0:Id is '{id}'; a tenant needs its own GUID that never changes",
            (await StartFailureAsync(Tenant(0, id, "acme", "Acme"))).Message,
            StringComparison.Ordinal);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Acme Corp")]
    public async Task Fails_on_start_with_a_tenant_without_a_valid_slug(string? slug) =>
        Assert.Contains(
            $"Moderato:MultiTenancy:Tenants:0:Slug is '{slug}'; a slug has lowercase letters, digits and inner hyphens",
            (await StartFailureAsync(Tenant(0, TestTenants.Acme, slug, "Acme"))).Message,
            StringComparison.Ordinal);

    [Fact]
    public async Task Fails_on_start_with_a_tenant_without_a_name() =>
        Assert.Contains(
            "Moderato:MultiTenancy:Tenants:0:Name is missing",
            (await StartFailureAsync(Tenant(0, TestTenants.Acme, "acme", null))).Message,
            StringComparison.Ordinal);

    [Fact]
    public async Task Fails_on_start_with_two_tenants_of_the_same_id_however_it_is_written() =>
        Assert.Contains(
            $"Moderato:MultiTenancy:Tenants: id '{TestTenants.Acme}' is used by more than one tenant (acme, globex)",
            (await StartFailureAsync(
                [
                    .. Tenant(0, TestTenants.Acme, "acme", "Acme"),
                    .. Tenant(1, TestTenants.Acme.ToUpperInvariant(), "globex", "Globex")
                ])).Message,
            StringComparison.Ordinal);

    [Fact]
    public async Task Fails_on_start_with_two_tenants_of_the_same_slug() =>
        Assert.Contains(
            "Moderato:MultiTenancy:Tenants: slug 'acme' is used by more than one tenant",
            (await StartFailureAsync(
                [
                    .. Tenant(0, TestTenants.Acme, "acme", "Acme"),
                    .. Tenant(1, TestTenants.Globex, "acme", "Acme again")
                ])).Message,
            StringComparison.Ordinal);

    [Fact]
    public async Task Needs_no_tenants_once_another_catalog_replaces_it()
    {
        var services = new ServiceCollection()
            .AddModeratoMultiTenancy(new ConfigurationBuilder().Build())
            .Replace(ServiceDescriptor.Singleton<ITenantCatalog>(new EmptyCatalog()));
        await using var provider = services.BuildServiceProvider();

        await StartAsync(provider);
    }

    [Fact]
    public void Is_not_registered_without_configuration()
    {
        using var provider = new ServiceCollection().AddModeratoMultiTenancy().BuildServiceProvider();

        Assert.Null(provider.GetService<ITenantCatalog>());
    }

    private sealed class EmptyCatalog : ITenantCatalog
    {
        public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TenantInfo>>([]);

        public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
            Task.FromResult<TenantInfo?>(null);
    }
}
