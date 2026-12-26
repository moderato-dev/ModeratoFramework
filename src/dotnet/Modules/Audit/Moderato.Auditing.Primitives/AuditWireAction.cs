namespace Moderato.Auditing.Primitives;

internal static class AuditWireAction
{
    public static string NameOf(AuditAction action) => action switch
    {
        AuditAction.Created => "created",
        AuditAction.Changed => "changed",
        AuditAction.Deleted => "deleted",
        AuditAction.Read => "read",
        AuditAction.Recorded => "recorded",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown audit action."),
    };

    public static AuditAction Parse(string action) => action switch
    {
        "created" => AuditAction.Created,
        "changed" => AuditAction.Changed,
        "deleted" => AuditAction.Deleted,
        "read" => AuditAction.Read,
        "recorded" => AuditAction.Recorded,
        _ => throw new FormatException($"'{action}' is not an audit action."),
    };
}
