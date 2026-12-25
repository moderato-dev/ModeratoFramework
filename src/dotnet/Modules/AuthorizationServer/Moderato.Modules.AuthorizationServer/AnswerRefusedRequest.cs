using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

// OpenIddict keeps an error it finds while checking the request here. The client waits for its answer: it gets every
// error, at an address that is registered as its own (RFC 6749, 4.1.2.1). Without one, ShowErrorToUser follows.
[SuppressMessage("Performance", "CA1812", Justification = "Created by OpenIddict.")]
internal sealed class SendErrorToClient(
    IOpenIddictApplicationManager applications
) : IOpenIddictServerHandler<OpenIddictServerEvents.ApplyAuthorizationResponseContext>
{
    // Right after OpenIddict's own choice of the address and the response mode; the state and the issuer follow.
    public static int Order => OpenIddictServerHandlers.Authentication.InferResponseMode.Descriptor.Order + 1;

    public async ValueTask HandleAsync(OpenIddictServerEvents.ApplyAuthorizationResponseContext context)
    {
        if (string.IsNullOrEmpty(context.Error))
            return;

        if (string.IsNullOrEmpty(context.RedirectUri))
            context.RedirectUri = await FindOwnAddressAsync(context);

        // The mode can be the error itself; the answer to an authorization code request is in the query.
        if (context.ResponseMode is not { } mode || !context.Options.ResponseModes.Contains(mode))
            context.ResponseMode = ResponseModes.Query;
    }

    private async ValueTask<string?> FindOwnAddressAsync(
        OpenIddictServerEvents.ApplyAuthorizationResponseContext context)
    {
        if (context.Request is not { ClientId: { Length: > 0 } clientId } request)
            return null;

        var ct = context.Transaction.GetHttpRequest()!.HttpContext.RequestAborted;
        if (await applications.FindByClientIdAsync(clientId, ct) is not { } application)
            return null;

        // Left out, it is the only one, as OpenIddict takes it for a request that is right.
        if (string.IsNullOrEmpty(request.RedirectUri))
            return await applications.GetRedirectUrisAsync(application, ct) is [var only] ? only : null;

        return await applications.ValidateRedirectUriAsync(application, request.RedirectUri, ct)
            ? request.RedirectUri
            : null;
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
