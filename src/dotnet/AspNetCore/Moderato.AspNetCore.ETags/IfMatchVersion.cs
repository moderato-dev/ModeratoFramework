using System.Reflection;
using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.ETags;

/// <summary>
/// The version a write is based on, from <c>If-Match</c>: an endpoint parameter on an endpoint with
/// <see cref="ETagEndpointConventionBuilderExtensions.RequireIfMatch"/>. The handler compares <see cref="Version"/>
/// with the stored aggregate version; another version is a stale-version error the endpoint maps to 412.
/// </summary>
public sealed record IfMatchVersion : IBindableFromHttpContext<IfMatchVersion>
{
    // Never reaches a handler: the RequireIfMatch filter answers 428/400 first.
    private static readonly IfMatchVersion Unchecked = new(-1);

    private IfMatchVersion(long version) => Version = version;

    /// <summary>The expected aggregate version.</summary>
    public long Version { get; }

    /// <summary>Binds the parameter from <c>If-Match</c>.</summary>
    /// <param name="context">The request.</param>
    /// <param name="parameter">The endpoint parameter.</param>
    /// <returns>The version.</returns>
    /// <exception cref="InvalidOperationException">The endpoint lacks <c>.RequireIfMatch()</c>.</exception>
    public static ValueTask<IfMatchVersion?> BindAsync(HttpContext context, ParameterInfo parameter)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.GetEndpoint()?.Metadata.GetMetadata<IfMatchMetadata>() is null)
        {
            throw new InvalidOperationException(
                $"Endpoint '{context.GetEndpoint()?.DisplayName}' takes an {nameof(IfMatchVersion)} but does not "
                + "require If-Match: add .RequireIfMatch() to its mapping.");
        }

        var headers = context.Request.Headers.IfMatch;
        return ValueTask.FromResult<IfMatchVersion?>(
            headers.Count == 1 && VersionETag.TryParse(headers[0], out var version)
                ? new IfMatchVersion(version)
                : Unchecked);
    }
}
