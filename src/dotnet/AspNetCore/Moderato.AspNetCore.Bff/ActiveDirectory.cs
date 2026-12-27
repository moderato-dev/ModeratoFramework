using System.DirectoryServices.AccountManagement;
using System.Runtime.Versioning;

namespace Moderato.AspNetCore.Bff;

// As the account the host runs under: a domain account, or the machine's. Trusted domains too: by the domain in the
// account name.
[SupportedOSPlatform("windows")]
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class ActiveDirectory(
    TimeProvider time
) : IWindowsDirectory
{
    // The API only blocks.
    public Task<WindowsAccount?> FindAsync(string sid, string accountName, CancellationToken ct) =>
        Task.Run(() => Find(sid, accountName), ct).WaitAsync(ct);

    private WindowsAccount? Find(string sid, string accountName)
    {
        var domain = accountName.Split('\\') is [var name, _] ? name : null;
        var isLocal = string.Equals(domain, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
        using var context = new PrincipalContext(isLocal ? ContextType.Machine : ContextType.Domain, domain);
        using var user = UserPrincipal.FindByIdentity(context, IdentityType.Sid, sid);
        if (user is null)
            return null;

        var isExpired = user.AccountExpirationDate is { } expiresAt && expiresAt <= time.GetUtcNow().UtcDateTime;
        if (user.Enabled == false || isExpired)
            return new WindowsAccount(IsEnabled: false, []);

        using var groups = user.GetAuthorizationGroups();
        return new WindowsAccount(IsEnabled: true, [.. groups.Select(group => group.Sid.Value)]);
    }
}
