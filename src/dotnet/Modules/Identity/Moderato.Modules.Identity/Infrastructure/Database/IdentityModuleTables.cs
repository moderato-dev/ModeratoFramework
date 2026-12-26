namespace Moderato.Modules.Identity.Infrastructure.Database;

/// <summary>
/// The identity module's schema and key sizes, shared by the DbContext and (as literals) its frozen migrations.
/// </summary>
public static class IdentityModuleTables
{
    /// <summary>The module's schema, and its name for the audit module: <c>AuditedModules(...)</c>.</summary>
    public const string Schema = "identity";

    internal const string Unbounded = "nvarchar(max)";

    /// <summary>
    /// Login provider and token name length (ASP.NET Core's <c>MaxLengthForKeys</c> of its templates).
    /// </summary>
    public const int LoginProviderMaxLength = 128;

    /// <summary>Provider key length: an OpenID Connect <c>sub</c> is at most 255 ASCII characters.</summary>
    public const int ProviderKeyMaxLength = 256;

    internal const string RolesTableName = "AppUserRoles";
    internal const string ManagedRolesTableName = "Roles";
    internal const string NamedTenantAdminsTableName = "NamedTenantAdmins";
    internal const string InvitationsTableName = "Invitations";
    internal const string InvitationEmailIndex = "UX_Invitations_Email";
    internal const string RoleKeyIndex = "UX_Roles_Key";
    internal const string RoleNameIndex = "UX_Roles_Name";
    internal const string UserSessionsTableName = "UserSessions";
    internal const string SecondStepsTableName = "SecondSteps";
    internal const string UserProfilesTableName = "UserProfiles";
    internal const string UserProfileKey = "PK_UserProfiles";

    // A shadow property of the user: a session that has another value has ended.
    internal const string SessionStampColumn = "SessionStamp";
    internal const string TenantIdColumn = "TenantId";

    // An OpenID Connect sub is case sensitive: two subjects that differ in case only are two people.
    internal const string KeyCollation = "Latin1_General_100_BIN2";
}
