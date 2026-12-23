using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;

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
    private const string Unbounded = "nvarchar(max)";

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(IdentityModuleTables.Schema);
        // The sizes of the frozen migration, where they differ from the default length.
        builder.Entity<IdentityUser>(user =>
        {
            user.Property(u => u.Id).HasMaxLength(IdentityModuleTables.UserIdMaxLength);
            user.Property(u => u.PasswordHash).HasColumnType(Unbounded);
            user.Property(u => u.SecurityStamp).HasColumnType(Unbounded);
            user.Property(u => u.ConcurrencyStamp).HasColumnType(Unbounded);
            user.Property(u => u.PhoneNumber).HasColumnType(Unbounded);
        });
        builder.Entity<IdentityUserClaim<string>>(claim =>
        {
            claim.Property(c => c.UserId).HasMaxLength(IdentityModuleTables.UserIdMaxLength);
            claim.Property(c => c.ClaimType).HasColumnType(Unbounded);
            claim.Property(c => c.ClaimValue).HasColumnType(Unbounded);
        });
        builder.Entity<IdentityUserLogin<string>>(login =>
        {
            login.Property(l => l.UserId).HasMaxLength(IdentityModuleTables.UserIdMaxLength);
            login.Property(l => l.ProviderDisplayName).HasColumnType(Unbounded);
            login.Property(l => l.LoginProvider).HasMaxLength(IdentityModuleTables.LoginProviderMaxLength);
            login.Property(l => l.ProviderKey).HasMaxLength(IdentityModuleTables.ProviderKeyMaxLength);
        });
        builder.Entity<IdentityUserToken<string>>(token =>
        {
            token.Property(t => t.UserId).HasMaxLength(IdentityModuleTables.UserIdMaxLength);
            token.Property(t => t.Value).HasColumnType(Unbounded);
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

    /// <summary>User ID length: the longest <c>nvarchar</c> key of a SQL Server index.</summary>
    internal const int UserIdMaxLength = 450;
}
