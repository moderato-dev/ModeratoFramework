using System.Diagnostics.CodeAnalysis;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace Moderato.Modules.AuthorizationServer;

// A client may ask a token for this app or a part of it (RFC 8707), never for something else.
[SuppressMessage("Performance", "CA1812", Justification = "Created by OpenIddict.")]
internal sealed class RequireResourceOfThisApp
    : IOpenIddictServerHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>,
        IOpenIddictServerHandler<OpenIddictServerEvents.ValidateTokenRequestContext>
{
    public ValueTask HandleAsync(OpenIddictServerEvents.ValidateAuthorizationRequestContext context) =>
        Check(context, context.Request);

    public ValueTask HandleAsync(OpenIddictServerEvents.ValidateTokenRequestContext context) =>
        Check(context, context.Request);

    private static ValueTask Check(OpenIddictServerEvents.BaseValidatingContext context, OpenIddictRequest request)
    {
        var app = context.BaseUri;
        if (!request.GetResources().All(resource => app is not null
            && Uri.TryCreate(resource, UriKind.Absolute, out var uri)
            && app.IsBaseOf(uri)))
            context.Reject(OpenIddictConstants.Errors.InvalidTarget, "The resource is not part of this app.");

        return ValueTask.CompletedTask;
    }
}
