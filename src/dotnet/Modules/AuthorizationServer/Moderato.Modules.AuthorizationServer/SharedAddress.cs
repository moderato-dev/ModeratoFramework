using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Moderato.MultiTenancy.AspNetCore;
using OpenIddict.Server;
using OpenIddict.Validation;

namespace Moderato.Modules.AuthorizationServer;

// One authorization server for every tenant path: /t/acme/connect/authorize is /connect/authorize, with one issuer.
internal static class SharedAddress
{
    public static (Uri? Base, Uri? Request) Of(HttpRequest request)
    {
        var pathBase = PathBaseOf(request);
        var host = request.Host.HasValue ? request.Host : new HostString("localhost");
        return (
            Create(UriHelper.BuildAbsolute(request.Scheme, host, pathBase)),
            Create(UriHelper.BuildAbsolute(request.Scheme, host, pathBase, request.Path, request.QueryString)));
    }

    public static PathString PathBaseOf(HttpRequest request) =>
        request.HttpContext.Features.Get<TenantPathFeature>()?.RootPathBase ?? request.PathBase;

    private static Uri? Create(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri : null;
}

[SuppressMessage("Performance", "CA1812", Justification = "Created by OpenIddict.")]
internal sealed class ShareServerAddress : IOpenIddictServerHandler<OpenIddictServerEvents.ProcessRequestContext>
{
    public ValueTask HandleAsync(OpenIddictServerEvents.ProcessRequestContext context)
    {
        if (context.Transaction.GetHttpRequest() is { } request)
            (context.BaseUri, context.RequestUri) = SharedAddress.Of(request);

        return ValueTask.CompletedTask;
    }
}

[SuppressMessage("Performance", "CA1812", Justification = "Created by OpenIddict.")]
internal sealed class ShareValidationAddress
    : IOpenIddictValidationHandler<OpenIddictValidationEvents.ProcessRequestContext>
{
    public ValueTask HandleAsync(OpenIddictValidationEvents.ProcessRequestContext context)
    {
        if (context.Transaction.GetHttpRequest() is { } request)
            (context.BaseUri, context.RequestUri) = SharedAddress.Of(request);

        return ValueTask.CompletedTask;
    }
}
