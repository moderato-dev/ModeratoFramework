using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Files.Tests.Fixtures;

/// <summary>A host with container <c>documents</c>, tenants acme (shared) and globex (own containers when
/// <c>UseTenantIsolation</c> is on) and an in-memory storage.</summary>
internal sealed class ShopHost : IDisposable
{
    public static readonly TenantId Acme = TenantId.Parse(TestTenants.Acme, null);
    public static readonly TenantId Globex = TenantId.Parse(TestTenants.Globex, null);

    private readonly IHost _host;

    public ShopHost(
        InMemoryBlobStore? store = null,
        Action<ModeratoFilesBuilder>? configure = null,
        bool hasTenants = true,
        params (string Key, string? Value)[] settings)
    {
        Store = store ?? new InMemoryBlobStore();
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Moderato:Files:ContainerCreation"] = "Create",
            ["Moderato:Files:Containers:documents:Delivery"] = "Stream",
            ["Moderato:MultiTenancy:Tenants:0:Id"] = TestTenants.Acme,
            ["Moderato:MultiTenancy:Tenants:0:Slug"] = "acme",
            ["Moderato:MultiTenancy:Tenants:0:Name"] = "Acme",
            ["Moderato:MultiTenancy:Tenants:1:Id"] = TestTenants.Globex,
            ["Moderato:MultiTenancy:Tenants:1:Slug"] = "globex",
            ["Moderato:MultiTenancy:Tenants:1:Name"] = "Globex",
        });
        builder.Configuration.AddInMemoryCollection(
            settings.Select(setting => KeyValuePair.Create($"Moderato:Files:{setting.Key}", setting.Value)));
        builder.Services.AddSingleton<TimeProvider>(Time);
        if (hasTenants)
            builder.Services.AddModeratoMultiTenancy(builder.Configuration);

        builder.AddModeratoFiles(files =>
        {
            files.UseAdapter("InMemory", services => services.AddSingleton<IBlobStore>(Store));
            configure?.Invoke(files);
        });
        _host = builder.Build();
    }

    public InMemoryBlobStore Store { get; }

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));

    public Task StartAsync() => _host.StartAsync(TestContext.Current.CancellationToken);

    public T InScopeOf<T>(TenantId? tenantId)
        where T : notnull
    {
        var scope = _host.Services.CreateScope();
        if (tenantId is { } id)
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(id);

        return scope.ServiceProvider.GetRequiredService<T>();
    }

    public void Dispose() => _host.Dispose();
}

public sealed class GlobexHasItsOwnDatabase : ITenantFileIsolation
{
    public Task<TenantFileIsolation> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<TenantFileIsolation>(
            tenantId == ShopHost.Globex ? new OwnContainers("globex") : new SharedContainers());
}
