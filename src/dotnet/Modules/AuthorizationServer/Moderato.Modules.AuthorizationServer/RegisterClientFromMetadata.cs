using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore;
using OpenIddict.Server;

namespace Moderato.Modules.AuthorizationServer;

// Before OpenIddict looks the client up: a client ID that is an address is registered from the document there.
[SuppressMessage("Performance", "CA1812", Justification = "Created by OpenIddict.")]
internal sealed class RegisterClientFromMetadata(
    SelfRegisteredClients clients
) : IOpenIddictServerHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>
{
    public async ValueTask HandleAsync(OpenIddictServerEvents.ValidateAuthorizationRequestContext context)
    {
        if (context.Request.ClientId is not { } clientId
            || !clientId.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return;

        var http = context.Transaction.GetHttpRequest()!.HttpContext;
        if (await clients.EnsureAsync(clientId, http, http.RequestAborted) is var (error, description))
            context.Reject(error, description);
    }
}

// The server metadata says how a client can register itself; which ways are open can change while the app runs.
[SuppressMessage("Performance", "CA1812", Justification = "Created by OpenIddict.")]
internal sealed class DescribeRegistration(
    ClientRegistrationEndpoint registration,
    McpClientAccess access
) : IOpenIddictServerHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>
{
    public ValueTask HandleAsync(OpenIddictServerEvents.HandleConfigurationRequestContext context)
    {
        // Every client is public; without this value a client looks for a way to prove itself.
        context.TokenEndpointAuthenticationMethods.Add("none");
        context.Metadata["client_id_metadata_document_supported"] = access.PlatformPolicy != McpClientPolicy.None;
        if (registration.IsOpen && context.BaseUri is { } app)
        {
            context.Metadata["registration_endpoint"] =
                new Uri(app, AuthorizationServerDefaults.RegistrationPath[1..]).AbsoluteUri;
        }

        return ValueTask.CompletedTask;
    }
}
