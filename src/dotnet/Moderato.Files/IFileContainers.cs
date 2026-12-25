using Moderato.MultiTenancy.Primitives;

namespace Moderato.Files;

/// <summary>Creates containers after start.</summary>
public interface IFileContainers
{
    /// <summary>Creates the own containers of a tenant, for the step that creates or moves a tenant; also under
    /// <see cref="ContainerCreation.Check"/>. Does nothing for a tenant in the shared containers.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    Task CreateForTenantAsync(TenantId tenantId, CancellationToken cancellationToken);
}
