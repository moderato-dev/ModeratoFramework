using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations;

/// <summary>Accounts with a one-time password: the person chooses an own one at the first sign-in. Frozen. Public only
/// because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_24_0007, "identity: one-time passwords")]
public sealed class AddOneTimePasswords : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        ALTER TABLE [identity].[AspNetUsers] ADD [HasOneTimePassword] bit NOT NULL
            CONSTRAINT [DF_AspNetUsers_HasOneTimePassword] DEFAULT 0;
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
