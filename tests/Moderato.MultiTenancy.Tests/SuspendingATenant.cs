using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.Tests;

public sealed class SuspendingATenant
{
    [Theory]
    [InlineData(TestTenants.Acme, false)]
    [InlineData(TestTenants.Globex, true)]
    [InlineData(TestTenants.Initech, true)]
    public async Task Only_the_work_of_the_suspended_tenant_waits(string tenantId, bool isOpen)
    {
        await using var provider = new ServiceCollection()
            .AddSingleton<ITenantCatalog>(new Tenants())
            .AddModeratoMultiTenancy()
            .BuildServiceProvider();

        Assert.Equal(isOpen, await IsOpenAsync(provider, new() { [ContextHeaders.TenantId] = tenantId }));
    }

    [Fact]
    public async Task Work_without_a_tenant_never_waits()
    {
        await using var provider = new ServiceCollection()
            .AddSingleton<ITenantCatalog>(new Tenants())
            .AddModeratoMultiTenancy()
            .BuildServiceProvider();

        Assert.True(await IsOpenAsync(provider, []));
    }

    [Fact]
    public async Task Without_a_catalog_nothing_waits()
    {
        await using var provider = new ServiceCollection().AddModeratoMultiTenancy().BuildServiceProvider();

        Assert.True(await IsOpenAsync(provider, new() { [ContextHeaders.TenantId] = TestTenants.Acme }));
    }

    private static async Task<bool> IsOpenAsync(IServiceProvider provider, Dictionary<string, string> headers)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.AreContextGatesOpenAsync(headers, TestContext.Current.CancellationToken);
    }

    private sealed class Tenants : ITenantCatalog
    {
        private static readonly TenantInfo[] All =
        [
            new(TenantId.Parse(TestTenants.Acme, null), TenantSlug.From("acme"), "Acme")
            {
                Status = TenantStatus.Suspended,
            },
            new(TenantId.Parse(TestTenants.Globex, null), TenantSlug.From("globex"), "Globex"),
        ];

        public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TenantInfo>>(All);

        public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(Array.Find(All, tenant => tenant.Id == tenantId));
    }
}
