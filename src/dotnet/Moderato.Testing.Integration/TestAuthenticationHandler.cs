using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.Testing.Integration;

/// <summary>
/// Signs in the user described by the <see cref="TestAuthenticationHeaders"/>; anonymous without a user ID.
/// </summary>
internal sealed class TestAuthenticationHandler(
    IOptionsMonitor<TestAuthenticationOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IHostEnvironment environment
) : AuthenticationHandler<TestAuthenticationOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (environment.IsProduction())
        {
            throw new InvalidOperationException(
                $"The test authentication scheme '{Scheme.Name}' signs in whoever the request headers name; it refuses "
                + "to run in Production. "
                + "It belongs in integration tests only (Moderato.Testing.Integration).");
        }

        var userId = Request.Headers[TestAuthenticationHeaders.UserId].ToString();
        if (userId.Length == 0)
            return Task.FromResult(AuthenticateResult.NoResult());

        List<Claim> claims = [new(Options.UserIdClaimType, userId)];
        claims.AddRange(
            Values(TestAuthenticationHeaders.TenantId).Select(tenant => new Claim(Options.TenantIdClaimType, tenant)));
        claims.AddRange(
            Values(TestAuthenticationHeaders.Permissions).Select(
                permission => new Claim(Options.PermissionClaimType, permission)));
        claims.AddRange(Values(TestAuthenticationHeaders.Roles).Select(role => new Claim(Options.RoleClaimType, role)));

        var identity = new ClaimsIdentity(claims, Scheme.Name, Options.UserIdClaimType, Options.RoleClaimType);
        return Task.FromResult(
            AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }

    private IEnumerable<string> Values(string header) =>
        Request.Headers[header].SelectMany(
            value => (value ?? string.Empty).Split(
                ',',
                StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
}
