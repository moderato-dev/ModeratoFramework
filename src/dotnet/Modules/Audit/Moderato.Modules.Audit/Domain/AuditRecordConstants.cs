namespace Moderato.Modules.Audit.Domain;

internal static class AuditRecordConstants
{
    public const int KeyMaxLength = 200;

    public const int EntityIdMaxLength = 200;

    public const int UserIdMaxLength = 128;

    public const string ChangeCategory = "change";

    public const string ReadCategory = "read";

    public const string SecurityCategory = "security";

    public const string CustomCategory = "custom";

    // The module that records security events (Moderato.Modules.Identity).
    public const string SecurityModule = "identity";

    // The entity type of a security event about an account.
    public const string UserEntityType = "user";

    public const int CategoryMaxLength = 16;

    public const int TraceIdLength = 32;

    public const int ApplicationMaxLength = 200;

    public const int ChannelMaxLength = 32;

    public const int SessionIdMaxLength = 128;
}
