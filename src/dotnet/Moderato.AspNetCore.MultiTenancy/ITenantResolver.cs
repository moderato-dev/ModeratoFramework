using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>
/// The project's tenant strategy: reads the tenant of a request (claim by default; header, host or route per project).
/// Scoped. A strategy where the client chooses the tenant must also check that the user belongs to it (return
/// <see langword="null"/> otherwise) and set <see cref="TenantResolutionOptions.UnknownTenantStatusCode"/> to 404.
/// </summary>
public interface ITenantResolver
{
    /// <summary>Reads the tenant ID of the request; runs after authentication.</summary>
    /// <param name="context">The request.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The raw tenant ID, or <see langword="null"/> when the request names none.</returns>
    ValueTask<string?> ResolveAsync(HttpContext context, CancellationToken cancellationToken);
}

/// <summary>
/// The default strategy: the claim <see cref="TenantResolutionOptions.ClaimType"/> of the signed-in user.
/// </summary>
/// <param name="claimType">The claim type.</param>
internal sealed class ClaimTenantResolver(
    string claimType
) : ITenantResolver
{
    public ValueTask<string?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(context.User.FindFirst(claimType)?.Value);
}
