using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace Moderato.AspNetCore.Bff;

// Only the Moderato claims: keeps the cookie small and the identity provider's vocabulary out of the app.
internal static class BffClaims
{
    public const string Subject = "sub";
    public const string Name = "name";
    public const string Email = "email";

    public static ClaimsPrincipal? ToSessionPrincipal(
        ClaimsPrincipal idToken,
        string scheme,
        BffOptions options,
        string? tenant,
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
        if (!string.IsNullOrEmpty(tenant))
            claims.Add(new Claim(tenantClaimType, tenant));
        claims.AddRange(Rights([.. Roles(idToken, options.RoleClaimType)], options, permissionClaimType));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, BffDefaults.CookieScheme, Name, ClaimTypes.Role));
    }

    // ADR-0036: the SID is the login's provider key; no SID (Negotiate on Linux) = no session. The user's group SIDs
    // never reach the cookie.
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
        claims.AddRange(Rights([.. groups], options, permissionClaimType));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, BffDefaults.CookieScheme, Name, ClaimTypes.Role));
    }

    // ADR-0036: sub is the Identity user id, the login's provider key.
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
        claims.AddRange(Rights(account.Roles, options, permissionClaimType));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, BffDefaults.CookieScheme, Name, ClaimTypes.Role));
    }

    // The same session with the permissions of now.
    public static ClaimsPrincipal WithPermissionsOf(
        ClaimsPrincipal signIn,
        ClaimsPrincipal session,
        BffOptions options,
        string permissionClaimType)
    {
        var identity = (ClaimsIdentity)session.Identity!;
        var isWindows = session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value == BffDefaults.WindowsScheme;
        var roles = isWindows
            ? signIn.FindAll(ClaimTypes.GroupSid).Select(claim => claim.Value)
            : Roles(signIn, options.RoleClaimType);
        var claims = identity.Claims
            .Where(claim => claim.Type != permissionClaimType && claim.Type != BffDefaults.RoleClaimType)
            .Select(claim => new Claim(claim.Type, claim.Value))
            .Concat(Rights([.. roles], options, permissionClaimType));
        return new ClaimsPrincipal(
            new ClaimsIdentity(claims, identity.AuthenticationType, identity.NameClaimType, identity.RoleClaimType));
    }

    // The permissions, and the known roles for the sign-in requirements.
    private static IEnumerable<Claim> Rights(
        IReadOnlyList<string> roles,
        BffOptions options,
        string permissionClaimType) =>
        Permissions(roles, options.RolePermissions)
            .Select(permission => new Claim(permissionClaimType, permission))
            .Concat(roles.Where(options.RolePermissions.ContainsKey)
                .Distinct(StringComparer.Ordinal)
                .Select(role => new Claim(BffDefaults.RoleClaimType, role)));

    private static IEnumerable<string> Permissions(
        IEnumerable<string> roles,
        IDictionary<string, IList<string>> rolePermissions) =>
        roles.SelectMany(role => rolePermissions.TryGetValue(role, out var permissions) ? permissions : [])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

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
