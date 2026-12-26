using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.Identity.Infrastructure;

/// <summary>The host's settings of the identity module: its database and, with tenants, the user scope.</summary>
public sealed class IdentityModuleBuilder
{
    /// <summary>The setting of the first password pepper, a secret an app with local accounts needs.
    /// In Development only, <c>builder.AddModeratoSharedSecret(IdentityModuleBuilder.PasswordPepperKey)</c> generates
    /// it; elsewhere the module itself requires a pepper, of any version.</summary>
    public const string PasswordPepperKey = $"{PasswordHashingOptions.Section}:Peppers:v1";

    internal IdentityModuleBuilder()
    {
    }

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    internal bool HasUsersPerTenant { get; private set; }

    internal ManagedRolesBuilder? Roles { get; private set; }

    internal AccountPageBuilder? AccountPage { get; private set; }

    internal BreachedPasswordsBuilder? BreachedPasswords { get; private set; }

    internal bool CanManageUsers { get; private set; }

    internal bool HasAdministration => CanManageUsers || Roles is not null;

    internal bool HasModule => HasAdministration || AccountPage is not null || Features.Count > 0;

    internal List<IdentityModuleFeature> Features { get; } = [];

    internal TimeSpan SignInHistoryKeptFor { get; private set; } = TimeSpan.FromDays(90);

    /// <summary>Every tenant has its own app users: one person in two tenants is two users, each with an own profile
    /// and roles; user names and logins are unique within a tenant (ADR-0062). A sign-in without a tenant is a user of
    /// the platform. An app with tenants must choose; one without tenants has nothing to choose.</summary>
    /// <returns>The same builder.</returns>
    public IdentityModuleBuilder UseUsersPerTenant()
    {
        HasUsersPerTenant = true;
        return this;
    }

    /// <summary>How long the sign-in history keeps the device and IP address of a sign-in. Default 90 days, as long as
    /// a session can last. The audit log keeps the sign-in itself, without them.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="time"/> is not positive.</exception>
    public IdentityModuleBuilder KeepSignInHistoryFor(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(time, TimeSpan.Zero);
        SignInHistoryKeptFor = time;
        return this;
    }

    /// <summary>Administrators manage the roles in the app (ADR-0061): who has which role, which static roles are on
    /// and which every new user gets; endpoints under <c>/api/moderato/identity</c>. Every static role then needs its
    /// levels: <c>AddRole(role, RoleLevels.Tenant, permissions)</c>. Not together with roles from claims.</summary>
    public IdentityModuleBuilder ManageRoles(Action<ManagedRolesBuilder>? configure = null)
    {
        Roles ??= new ManagedRolesBuilder();
        configure?.Invoke(Roles);
        return this;
    }

    /// <summary>Users see and change their own account: profile, password, avatar and sessions; endpoints under
    /// <c>/api/moderato/identity/account</c>. What an identity provider sends (name, e-mail address) is read-only.
    /// Also registers <c>IUserProfiles</c> for the other modules.</summary>
    /// <param name="configure">The app's own profile fields and avatars.</param>
    public IdentityModuleBuilder AddAccountPage(Action<AccountPageBuilder>? configure = null)
    {
        AccountPage ??= new AccountPageBuilder();
        configure?.Invoke(AccountPage);
        return this;
    }

    /// <summary>Administrators see and block the users in the app, without managing roles there: for roles from an
    /// identity provider (<c>UseProviderManagedUsers</c>), which are read-only on the page of a user, and for local
    /// accounts, which can get a one-time password. <see cref="ManageRoles"/> includes this.</summary>
    /// <returns>The same builder.</returns>
    public IdentityModuleBuilder ManageUsers()
    {
        CanManageUsers = true;
        return this;
    }

    /// <summary>Refuses a new password that is known from data leaks, wherever a password is set; the app chooses where
    /// to look. Off without this call. An own check: an <c>IPasswordValidator&lt;IdentityModuleUser&gt;</c>, registered
    /// after <c>AddIdentityModule</c>.</summary>
    /// <exception cref="ArgumentException"><paramref name="configure"/> chooses nothing.</exception>
    public IdentityModuleBuilder RefuseBreachedPasswords(Action<BreachedPasswordsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var settings = new BreachedPasswordsBuilder();
        configure(settings);
        if (settings is { HasCommonPasswords: false, HasHaveIBeenPwned: false })
        {
            throw new ArgumentException(
                "Choose where to look: UseCommonPasswords(), UseHaveIBeenPwned() or both.",
                nameof(configure));
        }

        BreachedPasswords = settings;
        return this;
    }

    /// <summary>Adds an opt-in feature of its own package (one package per security feature): its services, the
    /// messaging of the module and its endpoints. Not referenced means not wired.</summary>
    /// <param name="feature">The feature, e.g. from <c>AddAccountMails()</c>.</param>
    /// <returns>The same builder.</returns>
    public IdentityModuleBuilder AddFeature(IdentityModuleFeature feature)
    {
        ArgumentNullException.ThrowIfNull(feature);
        Features.Add(feature);
        return this;
    }

    /// <summary>The identity module's database: SQL Server (schema <c>identity</c>).</summary>
    /// <param name="connectionString">The connection string; often the application's database (one schema per
    /// module).</param>
    /// <param name="sqlServer">SQL Server options, e.g. <c>sql => sql.EnableRetryOnFailure()</c>.</param>
    /// <returns>The same builder.</returns>
    public IdentityModuleBuilder UseSqlServer(
        string connectionString,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        Database = (_, options) => options.UseSqlServer(connectionString, sqlServer);
        return this;
    }

    /// <summary>The identity module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>), read
    /// when the first <c>DbContext</c> is built: the host's registration needs no secrets (build-time OpenAPI
    /// generation, tools).</summary>
    public IdentityModuleBuilder UseSqlServerConnectionString(
        string name,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null,
        string? fallbackName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Database = (provider, options) => options.UseSqlServer(
            ConnectionString(provider.GetRequiredService<IConfiguration>(), name, fallbackName)
                ?? throw new InvalidOperationException(fallbackName is null
                    ? $"The identity module's connection string '{name}' is missing."
                    : $"The identity module's connection string '{name}' (or '{fallbackName}') is missing."),
            sqlServer);
        return this;
    }

    private static string? ConnectionString(IConfiguration configuration, string name, string? fallbackName) =>
        configuration.GetConnectionString(name) ?? (fallbackName is null
            ? null
            : configuration.GetConnectionString(fallbackName));
}
