#if (appUsers)
using Moderato.Modules.Identity.Contracts;
#endif
#if (tenantDb)
using Moderato.Modules.Tenants.Contracts;
#endif
#if (appUsers)
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
#endif
#if (tenantDb)
using Moderato.MultiTenancy.Primitives;
#endif

namespace ModeratoApp.Host.Seeding;

public static class DemoData
{
    public const string Command = "seed";
#if (tenantDb)

    public static IReadOnlyList<NewTenant> Tenants { get; } =
    [
        Tenant("0193f000-0000-7000-8000-000000000001", "acme"), Tenant("0193f000-0000-7000-8000-000000000002", "globex"),
    ];
#endif

#if (tenantDb || appUsers)
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
#if (tenantDb)
        await CreateTenantsAsync(services, cancellationToken);
#endif
#if (appUsers)
        await NameTenantAdminsAsync(services, cancellationToken);
#endif
#if (tenantDb && appUsers)
        await PlatformAdmin.CreateAsync(services, cancellationToken);
#endif
    }
#else
    public static Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        return Task.CompletedTask;
    }
#endif
#if (tenantDb)

    public static async Task CreateTenantsAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        await using var scope = services.CreateAsyncScope();
        foreach (var tenant in Tenants)
        {
            var created = await scope.ServiceProvider.GetRequiredService<ITenantCreator>().CreateAsync(
                tenant,
                cancellationToken);
            if (created.IsFailure && created.Error is not TenantExistsError)
                throw new InvalidOperationException($"Seeding failed at {tenant.Slug}: {created.Error}");
        }
    }

    private static NewTenant Tenant(string id, string slug) =>
        new(TenantSlug.From(slug), slug) { Id = TenantId.From(Guid.Parse(id)) };
#endif
#if (appUsers)

    // The persona <tenant>-admin becomes the admin of its tenant at the first sign-in.
    private static async Task NameTenantAdminsAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        foreach (var tenant in await services.GetRequiredService<ITenantCatalog>().GetAllAsync(cancellationToken))
        {
            await using var scope = services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant);
            var named = await scope.ServiceProvider.GetRequiredService<ITenantAdmins>().NameFirstAsync(
                $"admin@{tenant.Slug}.example",
                cancellationToken);
            if (named.IsFailure)
                throw new InvalidOperationException($"Seeding failed at {tenant.Slug}: {named.Error}");
        }
    }
#endif
}
