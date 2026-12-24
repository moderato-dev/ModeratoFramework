using Moderato.Modularity;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.Modules.Audit.Application;

// What a caller may read: per module its changes and its reads, and the security events.
internal sealed record AuditRights(
    IReadOnlyList<string> ChangesOf,
    IReadOnlyList<string> ReadsOf,
    bool CanReadSecurity
)
{
    public static string ChangesPermission(string module) => $"{ModuleName.ToKebabCase(module)}.audit.read-changes";

    public static string ReadsPermission(string module) => $"{ModuleName.ToKebabCase(module)}.audit.read-views";

    public static IReadOnlyList<string> Permissions(IReadOnlyList<string> modules) =>
    [
        .. modules.SelectMany(module => new[] { ChangesPermission(module), ReadsPermission(module) }),
        AuditPermissions.SecurityRead,
    ];

    public static AuditRights Of(IReadOnlySet<string> granted, IReadOnlyList<string> modules) => new(
        [.. modules.Where(module => granted.Contains(ChangesPermission(module)))],
        [.. modules.Where(module => granted.Contains(ReadsPermission(module)))],
        granted.Contains(AuditPermissions.SecurityRead));
}
