using Moderato.MultiTenancy.Primitives;

namespace Moderato.Files;

/// <summary>Where the files of a tenant lie; follows the isolation of its database. Without a registration every tenant
/// shares the containers, each in its own folder. Asked for every file operation: answer from memory.</summary>
public interface ITenantFileIsolation
{
    /// <summary>Finds the isolation of one tenant.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    Task<TenantFileIsolation> FindAsync(TenantId tenantId, CancellationToken cancellationToken);
}

/// <summary>The two ways to keep the files of a tenant apart.</summary>
public union TenantFileIsolation(SharedContainers, OwnContainers);

/// <summary>Shared database: the tenant has its own folder in the shared containers.</summary>
public sealed record SharedContainers;

/// <summary>Own database: the tenant has its own containers, <c>&lt;storage name&gt;-&lt;tenant ID&gt;</c>.</summary>
/// <param name="Account">The named account they lie in (<c>Accounts:&lt;name&gt;</c> of the adapter);
/// <see langword="null"/> = the account of the shared container.</param>
public sealed record OwnContainers(string? Account = null);
