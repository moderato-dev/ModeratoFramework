using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>An app without user sign-in (<c>--auth none</c>, ADR-0036).</summary>
public static class NoSignInServiceCollectionExtensions
{
    /// <summary>
    /// Registers one default authentication scheme that never signs anybody in: an endpoint that requires authorization
    /// answers 401 (challenge) or 403 (forbid) as Problem Details, instead of failing with 500 because no scheme
    /// exists. Endpoints that allow anonymous access are unaffected.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoNoSignIn(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddAuthentication(NoSignInHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, NoSignInHandler>(
            NoSignInHandler.SchemeName,
            null);
        return services;
    }
}

#pragma warning disable CA1812 // Instantiated by the authentication system.
internal sealed class NoSignInHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "NoSignIn";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.NoResult());

    protected override Task HandleChallengeAsync(AuthenticationProperties properties) =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized).ExecuteAsync(Context);

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) =>
        TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(Context);
}
