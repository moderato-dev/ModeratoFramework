using Moderato.Auditing.Primitives;
using Moderato.Modularity;
using Moderato.Modules.Audit.Contracts;
using Moderato.Modules.Audit.Domain;

namespace Moderato.Modules.Audit.Application;

// Units null = the whole tenant, also the records without a unit; otherwise only the records of these units.
internal sealed record AuditRight(
    string Permission,
    string Module,
    IReadOnlyList<string> Categories,
    IReadOnlySet<Guid>? Units
);

// What a caller may read: per module its changes and its reads, and the security events; each everywhere or per unit.
internal sealed record AuditRights(
    IReadOnlyList<AuditRight> Granted
)
{
    public bool IsNone => Granted.Count == 0;

    public bool IsForWholeTenant => Granted.Any(right => right.Units is null);

    public static string ChangesPermission(string module) => $"{ModuleName.ToKebabCase(module)}.audit.read-changes";

    public static string ReadsPermission(string module) => $"{ModuleName.ToKebabCase(module)}.audit.read-views";

    // Every right there is, as if it were granted for the whole tenant.
    public static IReadOnlyList<AuditRight> All(IReadOnlyList<string> modules) =>
    [
        .. modules.SelectMany(module => new AuditRight[]
        {
            new(
                ChangesPermission(module),
                module,
                [AuditRecordConstants.ChangeCategory, AuditRecordConstants.CustomCategory],
                Units: null),
            new(ReadsPermission(module), module, [AuditRecordConstants.ReadCategory], Units: null),
        }),
        new(
            AuditPermissions.SecurityRead,
            AuditRecordConstants.SecurityModule,
            [AuditRecordConstants.SecurityCategory],
            Units: null),
    ];

    public static IReadOnlyList<string> Permissions(IReadOnlyList<string> modules) =>
        [.. All(modules).Select(right => right.Permission)];
}
