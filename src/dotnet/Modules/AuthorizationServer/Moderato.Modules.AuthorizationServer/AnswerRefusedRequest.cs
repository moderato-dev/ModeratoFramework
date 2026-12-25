using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;

namespace Moderato.Modules.AuthorizationServer;

// OpenIddict keeps an error it finds while checking the request here. The client waits for its answer: it gets every
// error, at an address that is registered as its own (RFC 6749, 4.1.2.1).
[SuppressMessage("Performance", "CA1812", Justification = "Created by OpenIddict.")]
internal sealed class SendErrorToClient(
    IOpenIddictApplicationManager applications
) : IOpenIddictServerHandler<OpenIddictServerEvents.ApplyAuthorizationResponseContext>
{
    // Right after OpenIddict's own choice of the address; the state and the issuer follow.
    public static int Order => OpenIddictServerHandlers.Authentication.AttachRedirectUri.Descriptor.Order + 1;

    public async ValueTask HandleAsync(OpenIddictServerEvents.ApplyAuthorizationResponseContext context)
    {
        if (string.IsNullOrEmpty(context.Error)
            || !string.IsNullOrEmpty(context.RedirectUri)
            || context.Request is not { ClientId: { Length: > 0 } clientId, RedirectUri: { Length: > 0 } address })
            return;

        var ct = context.Transaction.GetHttpRequest()!.HttpContext.RequestAborted;
        if (await applications.FindByClientIdAsync(clientId, ct) is { } application
            && await applications.ValidateRedirectUriAsync(application, address, ct))
            context.RedirectUri = address;
    }
}

// An error that nobody else can get: the user reads it on a page of the app.
[SuppressMessage("Performance", "CA1812", Justification = "Created by OpenIddict.")]
internal sealed class ShowErrorToUser
    : IOpenIddictServerHandler<OpenIddictServerEvents.ApplyAuthorizationResponseContext>
{
    // After every way to send the answer to the client, before OpenIddict's own text.
    public static int Order =>
        OpenIddictServerAspNetCoreHandlers
            .ProcessStatusCodePagesErrorResponse<OpenIddictServerEvents.ApplyAuthorizationResponseContext>
            .Descriptor.Order - 1;

    public ValueTask HandleAsync(OpenIddictServerEvents.ApplyAuthorizationResponseContext context)
    {
        if (string.IsNullOrEmpty(context.Error))
            return ValueTask.CompletedTask;

        var http = context.Transaction.GetHttpRequest()!.HttpContext;
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Redirect(
            $"{http.Request.PathBase.ToUriComponent()}{AuthorizationServerDefaults.ConnectRefusedPath}"
            + $"?error={Uri.EscapeDataString(context.Error)}");
        context.HandleRequest();
        return ValueTask.CompletedTask;
    }
}
