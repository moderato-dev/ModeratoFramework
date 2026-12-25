using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using OpenIddict.Abstractions;

namespace Moderato.Modules.AuthorizationServer;

// The user a token is for, as the app knows it now. In a scope of its own, in the token's tenant: authentication runs
// before the request has a tenant.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ConnectedUsers(
    IServiceScopeFactory scopes,
    IOptions<TenantResolutionOptions> tenancy
)
{
    // The sign-in scheme of the session the connection was made from: a role source asks for it.
    public const string SchemeClaimType = BffDefaults.SignInSchemeClaimType;

    public string TenantClaimType => tenancy.Value.ClaimType;

    // Null: nobody is signed in.
    public ConsentOwner? OwnerOf(ClaimsPrincipal session) =>
        session.FindFirst(OpenIddictConstants.Claims.Subject)?.Value is { } user
            ? new ConsentOwner(user, session.FindFirst(TenantClaimType)?.Value)
            : null;

    // Null: the user or the tenant may not use the app (any more). A blocked user also loses every connection.
    public async Task<ConnectedUser?> FindAsync(ClaimsPrincipal token, CancellationToken ct)
    {
        if (!AppUserId.TryParse(
            token.FindFirst(OpenIddictConstants.Claims.Subject)?.Value,
            CultureInfo.InvariantCulture,
            out var id)
            || token.FindFirst(SchemeClaimType)?.Value is not { } scheme)
            return null;

        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        if (services.GetService<TenantContextAccessor>() is { } accessor)
        {
            if (!TenantId.TryParse(token.FindFirst(TenantClaimType)?.Value, null, out var tenantId)
                || await services.GetRequiredService<ITenantCatalog>().FindAsync(tenantId, ct)
                    is not { IsSuspended: false } tenant)
                return null;

            accessor.Set(tenant);
        }

        var user = await services.GetRequiredService<IAppUserStore>().FindByIdAsync(id, ct);
        if (user is { IsEnabled: false })
            await services.GetRequiredService<IUserConnections>().EndAllAsync(id, ct);

        return user is { IsEnabled: true }
            ? new ConnectedUser(
                user,
                await services.GetRequiredService<IAppUserPermissions>().GetAsync(user, scheme, ct))
            : null;
    }
}

internal sealed record ConnectedUser(AppUser User, IReadOnlyList<string> Permissions);
