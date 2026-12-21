using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace Moderato.AspNetCore.Bff;

/// <summary>
/// The session's principal from the ID token's: only the Moderato claims (<c>sub</c>, <c>name</c>, <c>email</c>,
/// tenant, permissions), the BFF session id and the sign-in scheme. Keeps the cookie small and the identity provider's
/// vocabulary out of the app.
/// </summary>
internal static class BffClaims
{
    public const string Subject = "sub";
    public const string Name = "name";
    public const string Email = "email";

    public static ClaimsPrincipal? ToSessionPrincipal(
        ClaimsPrincipal idToken,
        string scheme,
        BffOptions options,
        string tenantClaimType,
        string permissionClaimType)
    {
        var subject = idToken.FindFirst(Subject)?.Value;
        if (string.IsNullOrEmpty(subject))
            return null;

        var claims = new List<Claim>
        {
            new(Subject, subject),
            new(Name, idToken.FindFirst(Name)?.Value ?? idToken.FindFirst("preferred_username")?.Value ?? subject),
            new(BffDefaults.SessionIdClaimType, Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(16))),
            new(BffDefaults.SignInSchemeClaimType, scheme),
        };
        if (idToken.FindFirst(Email)?.Value is { Length: > 0 } email)
            claims.Add(new Claim(Email, email));
        if (idToken.FindFirst(options.TenantClaimType)?.Value is { Length: > 0 } tenant)
            claims.Add(new Claim(tenantClaimType, tenant));
        claims.AddRange(Permissions(Roles(idToken, options.RoleClaimType), options.RolePermissions)
            .Select(permission => new Claim(permissionClaimType, permission)));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, BffDefaults.CookieScheme, Name, ClaimTypes.Role));
    }

    /// <summary>
    /// The session's principal from a Windows (Negotiate) user: <c>sub</c> = the account's SID (ADR-0036: the SID is
    /// the login's provider key; no SID, e.g. Negotiate on Linux: <see langword="null"/>, no session), <c>name</c> =
    /// the account name, permissions from its groups (the identity's role claims) through
    /// <see cref="BffOptions.RolePermissions"/>. Nothing else of the Windows user (all its group SIDs) reaches the
    /// cookie.
    /// </summary>
    public static ClaimsPrincipal? ToWindowsSessionPrincipal(
        ClaimsPrincipal windows,
        string scheme,
        BffOptions options,
        string permissionClaimType)
    {
        var subject = windows.FindFirst(ClaimTypes.PrimarySid)?.Value;
        if (string.IsNullOrEmpty(subject))
            return null;

        var identity = windows.Identity as ClaimsIdentity;
        var claims = new List<Claim>
        {
            new(Subject, subject),
            new(Name, identity?.Name is { Length: > 0 } name ? name : subject),
            new(BffDefaults.SessionIdClaimType, Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(16))),
            new(BffDefaults.SignInSchemeClaimType, scheme),
        };
        var groups = identity is null ? [] : windows.FindAll(identity.RoleClaimType).Select(claim => claim.Value);
        claims.AddRange(
            Permissions(groups, options.RolePermissions).Select(
                permission => new Claim(permissionClaimType, permission)));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, BffDefaults.CookieScheme, Name, ClaimTypes.Role));
    }

    /// <summary>
    /// The session's principal from a local account (ASP.NET Core Identity): <c>sub</c> = the Identity user id
    /// (ADR-0036: the login's provider key), <c>name</c> = the user name, <c>email</c>, permissions from the account's
    /// role claims through <see cref="BffOptions.RolePermissions"/>.
    /// </summary>
    public static ClaimsPrincipal ToLocalSessionPrincipal(
        LocalAccount account,
        string scheme,
        BffOptions options,
        string permissionClaimType)
    {
        var claims = new List<Claim>
        {
            new(Subject, account.Id),
            new(Name, account.Name),
            new(BffDefaults.SessionIdClaimType, Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(16))),
            new(BffDefaults.SignInSchemeClaimType, scheme),
        };
        if (account.Email is { Length: > 0 } email)
            claims.Add(new Claim(Email, email));
        claims.AddRange(
            Permissions(account.Roles, options.RolePermissions).Select(
                permission => new Claim(permissionClaimType, permission)));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, BffDefaults.CookieScheme, Name, ClaimTypes.Role));
    }

    private static IEnumerable<string> Permissions(
        IEnumerable<string> roles,
        IDictionary<string, IList<string>> rolePermissions) =>
        roles.SelectMany(role => rolePermissions.TryGetValue(role, out var permissions) ? permissions : [])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

    /// <summary>
    /// <c>roles</c>: every value of that claim; <c>realm_access.roles</c>: the path into the JSON claim
    /// <c>realm_access</c>.
    /// </summary>
    private static IEnumerable<string> Roles(ClaimsPrincipal idToken, string roleClaimType)
    {
        var path = roleClaimType.Split('.');
        foreach (var claim in idToken.FindAll(path[0]))
        {
            if (path.Length == 1 && !claim.Value.StartsWith('[', StringComparison.Ordinal) && !claim.Value.StartsWith(
                '{',
                StringComparison.Ordinal))
            {
                yield return claim.Value;
                continue;
            }

            foreach (var role in FromJson(claim.Value, path.AsSpan(1).ToArray()))
                yield return role;
        }
    }

    private static List<string> FromJson(string json, string[] path)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var element = document.RootElement;
            foreach (var segment in path)
                if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(segment, out element))
                    return [];

            return element.ValueKind switch
            {
                JsonValueKind.Array => [
                    .. element.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(
                        item => item.GetString()!)
                ],
                JsonValueKind.String => [element.GetString()!],
                _ => [],
            };
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
