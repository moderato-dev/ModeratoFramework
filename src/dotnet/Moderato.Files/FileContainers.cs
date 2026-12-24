using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Files;

internal sealed class FileContainers(
    IBlobStore store,
    IOptions<FileStorageOptions> options,
    ITenantFileIsolation isolation,
    ITenantCatalog? tenants
) : IFileContainers
{
    // A container name has at most 63 characters; "-" and the tenant ID without hyphens take 33.
    public const int MaxStorageNameLengthPerTenant = 30;

    private readonly FileStorageOptions _options = options.Value;

    public static string StorageNameOf(string name, FileContainerOptions container) =>
        string.IsNullOrWhiteSpace(container.StorageName) ? name : container.StorageName;

    public async Task<BlobContainer> LocateAsync(
        string container,
        TenantId? tenantId,
        CancellationToken cancellationToken)
    {
        var settings = SettingsOf(container);
        var shared = SharedContainerOf(container, settings);
        if (tenantId is not { } tenant)
            return shared;

        var own = await OwnContainersOfTenantAsync(tenant, cancellationToken).ConfigureAwait(false);
        return own is null ? shared : OwnContainerOf(shared, own, tenant);
    }

    public FileContainerOptions SettingsOf(string container) =>
        _options.Containers.TryGetValue(container, out var settings)
            ? settings
            : throw new InvalidOperationException(
                $"Container '{container}' is not configured; add {FileStorageOptions.SectionName}:"
                + $"{nameof(FileStorageOptions.Containers)}:{container}.");

    public async Task CreateForTenantAsync(TenantId tenantId, CancellationToken cancellationToken)
    {
        foreach (var container in await OwnContainersOfAsync(tenantId, cancellationToken).ConfigureAwait(false))
            await store.CreateContainerAsync(container, cancellationToken).ConfigureAwait(false);
    }

    public async Task PrepareAsync(CancellationToken cancellationToken)
    {
        if (!store.CanCreateDownloadLinks)
            RequireStreaming();

        var missing = new List<BlobContainer>();
        foreach (var container in await AllAsync(cancellationToken).ConfigureAwait(false))
        {
            if (_options.ContainerCreation is ContainerCreation.Create)
                await store.CreateContainerAsync(container, cancellationToken).ConfigureAwait(false);
            else if (!await store.ContainerExistsAsync(container, cancellationToken).ConfigureAwait(false))
                missing.Add(container);
        }

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"Missing file containers: {string.Join(", ", missing)}. Create them with the infrastructure, or set "
                + $"{FileStorageOptions.SectionName}:{nameof(FileStorageOptions.ContainerCreation)} to Create.");
        }
    }

    private void RequireStreaming()
    {
        string[] redirecting =
        [
            .. _options.Containers.Where(container => container.Value.Delivery is FileDelivery.Redirect)
                .Select(container => $"'{container.Key}'"),
        ];
        if (redirecting.Length > 0)
        {
            throw new InvalidOperationException(
                $"This storage has no download links, so the delivery of {string.Join(", ", redirecting)} cannot be "
                + "Redirect; choose Stream.");
        }
    }

    private async Task<IReadOnlyCollection<BlobContainer>> AllAsync(CancellationToken cancellationToken)
    {
        var containers = _options.Containers
            .Select(container => SharedContainerOf(container.Key, container.Value))
            .ToHashSet();
        if (tenants is null || isolation is SharedTenantContainers)
            return containers;

        foreach (var tenant in await tenants.GetAllAsync(cancellationToken).ConfigureAwait(false))
            containers.UnionWith(await OwnContainersOfAsync(tenant.Id, cancellationToken).ConfigureAwait(false));

        return containers;
    }

    private async Task<IReadOnlyList<BlobContainer>> OwnContainersOfAsync(
        TenantId tenantId,
        CancellationToken cancellationToken)
    {
        if (await OwnContainersOfTenantAsync(tenantId, cancellationToken).ConfigureAwait(false) is not { } own)
            return [];

        return
        [
            .. _options.Containers
                .Select(container => OwnContainerOf(SharedContainerOf(container.Key, container.Value), own, tenantId))
                .Distinct(),
        ];
    }

    private async Task<OwnContainers?> OwnContainersOfTenantAsync(
        TenantId tenantId,
        CancellationToken cancellationToken)
    {
        var found = await isolation.FindAsync(tenantId, cancellationToken).ConfigureAwait(false);
        return found switch
        {
            OwnContainers own => own,
            SharedContainers => null,
        };
    }

    private static BlobContainer SharedContainerOf(string name, FileContainerOptions container) =>
        new(string.IsNullOrWhiteSpace(container.Account) ? null : container.Account, StorageNameOf(name, container));

    private static BlobContainer OwnContainerOf(BlobContainer shared, OwnContainers own, TenantId tenantId) =>
        new(own.Account ?? shared.Account, $"{shared.Name}-{tenantId.Value:N}");
}
