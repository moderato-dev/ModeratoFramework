using Microsoft.AspNetCore.Builder;

namespace Moderato.AspNetCore.Bff;

/// <summary>
/// Marks endpoints as API of the BFF: the anti-forgery header rule of <c>UseModeratoBff()</c> applies to them.
/// </summary>
public static class BffEndpointConventionBuilderExtensions
{
    /// <summary>
    /// Requests that carry the session cookie must carry <c>X-CSRF: 1</c>, whatever the method; otherwise 400
    /// <see cref="BffProblemCodes.CsrfHeaderRequired"/>. Apply it to the group of all module endpoints:
    /// <c>app.MapGroup("").RequireBffCsrfHeader().MapModules()</c>.
    /// </summary>
    /// <typeparam name="TBuilder">An endpoint or group builder.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <returns>The same builder.</returns>
    public static TBuilder RequireBffCsrfHeader<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.WithMetadata(BffCsrfHeaderMetadata.Instance);
    }
}

/// <summary>
/// Endpoint metadata of <see cref="BffEndpointConventionBuilderExtensions.RequireBffCsrfHeader{TBuilder}"/>.
/// </summary>
public sealed class BffCsrfHeaderMetadata
{
    private BffCsrfHeaderMetadata()
    {
    }

    /// <summary>The one instance.</summary>
    public static BffCsrfHeaderMetadata Instance { get; } = new();
}
