namespace Moderato.Modules.Identity.Application;

// The endpoint's audit scope and the record in it.
internal static class IdentityAuditKeys
{
    public const string UserSessionEnded = "audit.identity.user-session-ended";
    public const string UserSessionsEnded = "audit.identity.user-sessions-ended";
    public const string OwnSessionEnded = "audit.identity.own-session-ended";
    public const string OwnSessionsEnded = "audit.identity.own-sessions-ended";
}
