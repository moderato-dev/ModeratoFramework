namespace Moderato.Modules.Identity.Infrastructure.Database;

// What the second step of an account needs, next to TwoFactorEnabled of the user. Always saved together with the user:
// the concurrency stamp of the user protects both.
internal sealed class SecondStepRow
{
    public Guid UserId { get; init; }

    // Encrypted; null: no authenticator app.
    public string? AuthenticatorKey { get; set; }

    // The time step of the last accepted code: that code and older ones do not work again.
    public long LastTimeStep { get; set; }

    // Separated by a space; a used code is gone.
    public string RecoveryCodeHashes { get; set; } = "";

    // After a reset: the next sign-in asks to set up a new second step.
    public bool IsSetUpRequired { get; set; }

    public DateTimeOffset? ResetCodeSentAt { get; set; }
}
