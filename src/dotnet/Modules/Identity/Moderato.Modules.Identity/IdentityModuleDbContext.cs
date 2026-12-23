using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Moderato.Modules.Identity;

/// <summary>
/// The identity module's own DbContext: ASP.NET Core Identity's user tables (accounts, claims, logins, tokens; schema
/// version 1) in schema <c>identity</c>. No Identity roles: roles come from the app's one role source (ADR-0036). Login
/// keys are sized to fit a SQL Server index key and an OpenID Connect subject (logins of other schemes: #165).
/// </summary>
internal sealed class IdentityModuleDbContext(
    DbContextOptions<IdentityModuleDbContext> options
) : IdentityUserContext<IdentityUser>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(IdentityModuleTables.Schema);
        builder.Entity<IdentityUserLogin<string>>(login =>
        {
            login.Property(l => l.LoginProvider).HasMaxLength(IdentityModuleTables.LoginProviderMaxLength);
            login.Property(l => l.ProviderKey).HasMaxLength(IdentityModuleTables.ProviderKeyMaxLength);
        });
        builder.Entity<IdentityUserToken<string>>(token =>
        {
            token.Property(t => t.LoginProvider).HasMaxLength(IdentityModuleTables.LoginProviderMaxLength);
            token.Property(t => t.Name).HasMaxLength(IdentityModuleTables.LoginProviderMaxLength);
        });
    }
}

/// <summary>
/// The identity module's schema and key sizes, shared by the DbContext and (as literals) its frozen migration.
/// </summary>
public static class IdentityModuleTables
{
    /// <summary>The module's schema.</summary>
    public const string Schema = "identity";

    /// <summary>
    /// Login provider and token name length (ASP.NET Core's <c>MaxLengthForKeys</c> of its templates).
    /// </summary>
    public const int LoginProviderMaxLength = 128;

    /// <summary>Provider key length: an OpenID Connect <c>sub</c> is at most 255 ASCII characters.</summary>
    public const int ProviderKeyMaxLength = 256;
}
