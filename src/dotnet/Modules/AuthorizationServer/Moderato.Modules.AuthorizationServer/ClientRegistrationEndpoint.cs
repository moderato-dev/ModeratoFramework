using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

// Dynamic client registration (RFC 7591), for clients without a metadata document. OpenIddict 7.5 has none.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ClientRegistrationEndpoint(
    SelfRegisteredClients clients,
    McpClientAccess access,
    SelfRegistrationLimiter limiter
)
{
    private const string InvalidMetadata = "invalid_client_metadata";

    private static readonly string[] SupportedGrantTypes = [GrantTypes.AuthorizationCode, GrantTypes.RefreshToken];
    private static readonly string[] SupportedResponseTypes = [ResponseTypes.Code];

    // Nothing is known about such a client, so only a platform that lets every client in takes it.
    public bool IsOpen => access.PlatformPolicy == McpClientPolicy.All;

    public async Task<bool> TryHandleAsync(HttpContext http)
    {
        if (!HttpMethods.IsPost(http.Request.Method)
            || !http.Request.Path.Equals(AuthorizationServerDefaults.RegistrationPath, StringComparison.Ordinal))
            return false;

        http.Response.Headers.CacheControl = "no-store";
        if (!IsOpen)
        {
            await RefuseAsync(
                http,
                StatusCodes.Status403Forbidden,
                Errors.AccessDenied,
                "The app does not let clients register themselves.");
            return true;
        }

        if (!limiter.TryAcquire(http, out var retryAfter))
        {
            http.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            await RefuseAsync(
                http,
                StatusCodes.Status429TooManyRequests,
                Errors.TemporarilyUnavailable,
                "Too many new clients from this address; try again later.");
            return true;
        }

        string? problem;
        if (await ReadAsync(http) is not { } json)
            problem = "Send the client metadata as application/json.";
        else if (ClientMetadata.Read(json, out problem) is { } metadata)
        {
            await RegisterAsync(http, metadata);
            return true;
        }

        await RefuseAsync(http, StatusCodes.Status400BadRequest, InvalidMetadata, problem!);
        return true;
    }

    private async Task RegisterAsync(HttpContext http, ClientMetadata metadata)
    {
        var (clientId, registeredAt) = await clients.RegisterAsync(metadata, http.RequestAborted);
        var answer = new Dictionary<string, object>
        {
            ["client_id"] = clientId,
            ["client_id_issued_at"] = registeredAt.ToUnixTimeSeconds(),
            ["redirect_uris"] = metadata.RedirectUris.Select(uri => uri.OriginalString),
            ["grant_types"] = SupportedGrantTypes,
            ["response_types"] = SupportedResponseTypes,
            ["token_endpoint_auth_method"] = "none",
        };
        if (metadata.Name is { } name)
            answer["client_name"] = name;
        http.Response.StatusCode = StatusCodes.Status201Created;
        await http.Response.WriteAsJsonAsync(answer, http.RequestAborted);
    }

    // Null: no JSON, or too much of it.
    private static async Task<JsonElement?> ReadAsync(HttpContext http)
    {
        if (!http.Request.HasJsonContentType() || http.Request.ContentLength > ClientMetadata.MaxBytes)
            return null;

        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
            size.MaxRequestBodySize = ClientMetadata.MaxBytes;
        try
        {
            return await http.Request.ReadFromJsonAsync<JsonElement>(http.RequestAborted);
        }
        catch (Exception exception) when (exception is JsonException or BadHttpRequestException)
        {
            return null;
        }
    }

    private static Task RefuseAsync(HttpContext http, int status, string error, string description)
    {
        http.Response.StatusCode = status;
        return http.Response.WriteAsJsonAsync(
            new Dictionary<string, string> { ["error"] = error, ["error_description"] = description },
            http.RequestAborted);
    }
}
