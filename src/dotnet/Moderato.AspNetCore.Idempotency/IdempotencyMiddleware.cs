using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.Context;
using Moderato.Idempotency.Abstractions;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.AspNetCore.Idempotency;

/// <summary>
/// For endpoints with <see cref="IdempotencyKeyMetadata"/>: claims the key in the store, runs the endpoint with its
/// response buffered, then stores (complete) or drops (abandon) it before the response leaves.
/// </summary>
internal sealed partial class IdempotencyMiddleware(
    RequestDelegate next,
    IOptions<IdempotencyOptions> options,
    TimeProvider time,
    ILogger<IdempotencyMiddleware> logger
)
{
    /// <summary><see cref="HttpContext.Items"/> key: set when this middleware handled the request.</summary>
    public static readonly object Marker = new();

    private const int MaxKeyLength = 255;

    public async Task InvokeAsync(HttpContext context)
    {
        var endpoint = context.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<IdempotencyKeyMetadata>() is null)
        {
            await next(context);
            return;
        }

        context.Items[Marker] = true;
        var headers = context.Request.Headers[IdempotencyHeaders.Key];
        if (headers.Count == 0)
        {
            await Problems.Create(StatusCodes.Status400BadRequest, IdempotencyProblemCodes.KeyMissing,
                "This request requires an Idempotency-Key header.").ExecuteAsync(context);
            return;
        }

        if (headers.Count != 1 || !IsValidKey(headers[0]))
        {
            await Problems.Create(StatusCodes.Status400BadRequest, IdempotencyProblemCodes.KeyInvalid,
                "Idempotency-Key must be one value of 1 to 255 visible ASCII characters.").ExecuteAsync(context);
            return;
        }

        var key = new IdempotencyKey(TenantOf(context), UserOf(context), EndpointOf(context, endpoint), headers[0]!);
        var store = StoreOf(context, endpoint);
        var request = new IdempotencyRequest(
            key,
            await HashAsync(context.Request),
            time.GetUtcNow() + options.Value.Retention);
        var claim = await store.BeginAsync(request, context.RequestAborted);
        switch (claim.Status)
        {
            case IdempotencyClaimStatus.Claimed:
                await RunAsync(context, store, key);
                break;
            case IdempotencyClaimStatus.Completed:
                await ReplayAsync(context.Response, claim.Response!);
                break;
            case IdempotencyClaimStatus.InFlight:
                context.Response.Headers.RetryAfter =
                    Math.Ceiling(options.Value.InFlightRetryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                await Problems.Create(StatusCodes.Status409Conflict, IdempotencyProblemCodes.InFlight,
                    "A request with this Idempotency-Key is still being processed. Retry later.").ExecuteAsync(context);
                break;
            default:
                await Problems.Create(StatusCodes.Status422UnprocessableEntity, IdempotencyProblemCodes.KeyReused,
                    "This Idempotency-Key was used for another request. Use a new key for a new request.").ExecuteAsync(
                        context);
                break;
        }
    }

    /// <summary>
    /// Stored: 2xx (the effect happened) and the handler's final business answers 404, 410, 422 (no effect; a retry of
    /// the same attempt gets the same answer). Not stored, so a retry runs again: everything else, notably 400, 409,
    /// 412, 429, 5xx.
    /// </summary>
    /// <param name="status">The response status.</param>
    /// <returns>Whether the response is stored and replayed.</returns>
    internal static bool IsStored(int status) =>
        status is (>= 200 and < 300) or StatusCodes.Status404NotFound or StatusCodes.Status410Gone
            or StatusCodes.Status422UnprocessableEntity;

    private static bool IsValidKey(string? key) =>
        key is { Length: > 0 and <= MaxKeyLength } && key.All(character => character is >= '!' and <= '~');

    private static string? TenantOf(HttpContext context) =>
        context.RequestServices.GetService<ITenantContext>()?.TenantId is { } tenantId ? tenantId.Value : null;

    // ICurrentUser when the user middleware ran; otherwise the principal, so keys never cross users.
    private static string? UserOf(HttpContext context) =>
        context.RequestServices.GetService<ICurrentUser>()?.UserId ?? context.User.FindFirst(
            ClaimTypes.NameIdentifier)?.Value;

    private static string EndpointOf(HttpContext context, Endpoint endpoint) =>
        $"{context.Request.Method} {(endpoint is RouteEndpoint route
            ? route.RoutePattern.RawText
            : endpoint.DisplayName)}";

    // Named on the endpoint (required) > the module that mapped it (MapModules), when it has its own store > the
    // default store.
    private static IIdempotencyStore StoreOf(HttpContext context, Endpoint endpoint)
    {
        var services = context.RequestServices;
        if (endpoint.Metadata.GetMetadata<IdempotencyStoreMetadata>() is { } named)
            return services.GetRequiredKeyedService<IIdempotencyStore>(named.ServiceKey);

        return endpoint.Metadata.GetMetadata<ModuleEndpointMetadata>() is { } module
            && services.GetKeyedService<IIdempotencyStore>(module.ModuleName) is { } moduleStore
                ? moduleStore
                : services.GetRequiredService<IIdempotencyStore>();
    }

    private static async Task<string> HashAsync(HttpRequest request)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes($"{request.Method}\n{request.Path}{request.QueryString}\n"));

        request.EnableBuffering();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, request.HttpContext.RequestAborted)) > 0)
        {
            hash.AppendData(buffer, 0, read);
        }

        request.Body.Position = 0;
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static async Task ReplayAsync(HttpResponse response, IdempotentResponse stored)
    {
        response.StatusCode = stored.StatusCode;
        foreach (var (name, value) in stored.Headers)
        {
            response.Headers[name] = value;
        }

        response.Headers[IdempotencyHeaders.Replayed] = "true";
        await WriteBodyAsync(response, stored.Body);
    }

    private static async Task WriteBodyAsync(HttpResponse response, ReadOnlyMemory<byte> body)
    {
        if (body.IsEmpty)
            return;

        response.ContentLength ??= body.Length;
        await response.Body.WriteAsync(body, response.HttpContext.RequestAborted);
    }

    private async Task RunAsync(HttpContext context, IIdempotencyStore store, IdempotencyKey key)
    {
        IdempotentResponse response;
        var original = context.Features.GetRequiredFeature<IHttpResponseBodyFeature>();
        using (var buffer = new MemoryStream())
        {
            var capture = new StreamResponseBodyFeature(buffer, original);
            context.Features.Set<IHttpResponseBodyFeature>(capture);
            try
            {
                await next(context);
                await capture.CompleteAsync();
            }
            catch
            {
                await TryAbandonAsync(store, key);
                throw;
            }
            finally
            {
                context.Features.Set(original);
            }

            response = new IdempotentResponse(
                context.Response.StatusCode,
                SelectHeaders(context.Response.Headers),
                buffer.ToArray());
        }

        if (IsStored(response.StatusCode))
        {
            try
            {
                // No cancellation: the handler ran; a client that went away must still find its response on retry.
                await store.CompleteAsync(key, response, CancellationToken.None);
            }
            catch
            {
                await TryAbandonAsync(store, key);
                throw;
            }
        }
        else
        {
            await store.AbandonAsync(key, CancellationToken.None);
        }

        await WriteBodyAsync(context.Response, response.Body);
    }

    private Dictionary<string, string> SelectHeaders(IHeaderDictionary headers) =>
        headers.Where(header => options.Value.ReplayedHeaders.Contains(header.Key))
            .ToDictionary(header => header.Key, header => header.Value.ToString(), StringComparer.OrdinalIgnoreCase);

    private async Task TryAbandonAsync(IIdempotencyStore store, IdempotencyKey key)
    {
        try
        {
            await store.AbandonAsync(key, CancellationToken.None);
        }
#pragma warning disable CA1031 // The original failure is rethrown by the caller; a failing abandon must not hide it.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogAbandonFailed(logger, exception, key.Endpoint);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Abandoning an idempotency claim of {Endpoint} failed; the claim ends with its unit of work.")]
    private static partial void LogAbandonFailed(ILogger logger, Exception exception, string endpoint);
}
