using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

// An application asks only for the permission groups it may have (PermissionGroups.AllowedFor).
[SuppressMessage("Performance", "CA1812", Justification = "Created by OpenIddict.")]
internal sealed class RequireAllowedGroups(
    IOpenIddictApplicationManager applications,
    PermissionGroups groups
) : IOpenIddictServerHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>,
    IOpenIddictServerHandler<OpenIddictServerEvents.ValidateTokenRequestContext>
{
    public ValueTask HandleAsync(OpenIddictServerEvents.ValidateAuthorizationRequestContext context) =>
        CheckAsync(context, context.Request);

    public ValueTask HandleAsync(OpenIddictServerEvents.ValidateTokenRequestContext context) =>
        CheckAsync(context, context.Request);

    private async ValueTask CheckAsync(
        OpenIddictServerEvents.BaseValidatingContext context,
        OpenIddictRequest request)
    {
        var ct = context.Transaction.GetHttpRequest()!.HttpContext.RequestAborted;
        var application = await applications.FindByClientIdAsync(request.ClientId!, ct);
        var allowed = groups.AllowedFor(
            await applications.GetPropertiesAsync(application!, ct),
            await applications.GetPermissionsAsync(application!, ct));
        if (request.GetScopes().Any(
            scope => scope is not (Scopes.OfflineAccess or Scopes.OpenId) && !allowed.Contains(scope)))
            context.Reject(Errors.InvalidRequest, "The application asks for a permission group it may not have.");
    }
}
