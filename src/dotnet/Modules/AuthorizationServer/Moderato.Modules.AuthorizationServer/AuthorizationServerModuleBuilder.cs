using System.Security.Cryptography.X509Certificates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>The host's choices for the authorization server: its database, its certificates, the permission groups
/// of the app and which AI products may connect.</summary>
public sealed class AuthorizationServerModuleBuilder
{
    internal AuthorizationServerModuleBuilder()
    {
    }

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    internal Func<IServiceProvider, AuthorizationServerCertificates>? Certificates { get; private set; }

    internal PermissionGroups Groups { get; } = new();

    internal Action<PermissionOptions> Effects { get; private set; } = _ => { };

    internal Action<McpClientSettings>? McpClients { get; private set; }

    internal ConsentMemory? ConsentMemory { get; private set; }

    internal NewConnectionNotice? ConnectionNotice { get; private set; }

    internal HashSet<string> PersonalKeyGroups { get; } = new(StringComparer.Ordinal);

    /// <summary>Whether the user is asked again when an application connects again: the app's own default.
    /// Configuration (<see cref="ConsentSettings.Section"/>) and the platform admin can change it, a tenant can only be
    /// stricter. The host does not start without a choice from one of them.</summary>
    /// <param name="memory">The choice.</param>
    public AuthorizationServerModuleBuilder UseConsentMemory(ConsentMemory memory)
    {
        ConsentMemory = memory;
        return this;
    }

    /// <summary>Whether a user hears that a new application got access to their account. Required, no default.
    /// </summary>
    /// <param name="notice">The choice.</param>
    public AuthorizationServerModuleBuilder UseNewConnectionNotice(NewConnectionNotice notice)
    {
        ConnectionNotice = notice;
        return this;
    }

    /// <summary>Which AI products may connect: the app's own default. Configuration
    /// (<see cref="McpClientSettings.Section"/>) and the platform admin can change it, a tenant can only narrow it. The
    /// host does not start without a <see cref="McpClientSettings.Policy"/> from one of them.</summary>
    /// <param name="choose">Sets the policy and the allow-list.</param>
    public AuthorizationServerModuleBuilder UseMcpClients(Action<McpClientSettings> choose)
    {
        ArgumentNullException.ThrowIfNull(choose);
        McpClients = choose;
        return this;
    }

    /// <summary>Lets users make personal keys (<see cref="IPersonalKeys"/>) and says which permission groups a key may
    /// have: a key for an AI agent gets <c>read</c> and <c>propose</c>, never <c>decide</c>. Without this call no key
    /// can be made. A key never does more than its user may.</summary>
    /// <param name="groups">Groups declared with <c>AddPermissionGroup</c>.</param>
    public AuthorizationServerModuleBuilder AllowPersonalKeys(params IEnumerable<string> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        PersonalKeyGroups.UnionWith(groups);
        return this;
    }

    /// <summary>Declares a permission group (<c>read</c>, <c>propose</c>, <c>decide</c>): an OAuth scope an
    /// application may ask for; a call never gets more than its user may do. The same name again adds to the group.
    /// The user reads the translation <c>permission-group.&lt;name&gt;</c>.</summary>
    /// <param name="name">The name; stored with every connection, so renaming ends the access it gave.</param>
    /// <param name="permissions">Permissions the modules declare.</param>
    public AuthorizationServerModuleBuilder AddPermissionGroup(string name, params IEnumerable<string> permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        Groups.Add(name, permissions);
        return this;
    }

    /// <summary>As <see cref="AddPermissionGroup(string, IEnumerable{string})"/>, and says what the group does at most:
    /// AI clients show it with each tool (read-only, destructive) and ask their user first.</summary>
    /// <param name="name">The name; stored with every connection, so renaming ends the access it gave.</param>
    /// <param name="effect">What the use cases behind the permissions do at most.</param>
    /// <param name="permissions">Permissions the modules declare.</param>
    public AuthorizationServerModuleBuilder AddPermissionGroup(
        string name,
        PermissionEffect effect,
        params IEnumerable<string> permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        string[] added = [.. permissions];
        Groups.Add(name, added);
        Effects += options => options.SetEffect(effect, added);
        return this;
    }

    /// <summary>The module's database: SQL Server (schema <c>oauth</c>).</summary>
    /// <param name="connectionString">The connection string; often the application's database.</param>
    /// <param name="sqlServer">SQL Server options, e.g. <c>sql => sql.EnableRetryOnFailure()</c>.</param>
    public AuthorizationServerModuleBuilder UseSqlServer(
        string connectionString,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        Database = (_, options) => options.UseSqlServer(connectionString, sqlServer);
        return this;
    }

    /// <summary>The module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>), read when the
    /// first <c>DbContext</c> is built.</summary>
    public AuthorizationServerModuleBuilder UseSqlServerConnectionString(
        string name,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null,
        string? fallbackName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Database = (provider, options) => options.UseSqlServer(
            ConnectionString(provider.GetRequiredService<IConfiguration>(), name, fallbackName)
                ?? throw new InvalidOperationException(fallbackName is null
                    ? $"The authorization server's connection string '{name}' is missing."
                    : $"The authorization server's connection string '{name}' (or '{fallbackName}') is missing."),
            sqlServer);
        return this;
    }

    /// <summary>The certificates for the tokens, from a store of the host's choice; read once, at start. Several may be
    /// active: the one that expires last makes new tokens, the others still read existing ones.</summary>
    public AuthorizationServerModuleBuilder UseCertificates(
        Func<IServiceProvider, AuthorizationServerCertificates> certificates)
    {
        ArgumentNullException.ThrowIfNull(certificates);
        Certificates = certificates;
        return this;
    }

    private static string? ConnectionString(IConfiguration configuration, string name, string? fallbackName) =>
        configuration.GetConnectionString(name) ?? (fallbackName is null
            ? null
            : configuration.GetConnectionString(fallbackName));
}

/// <summary>The certificates of the authorization server: RSA, with their private key.</summary>
/// <param name="Signing">Prove that a token comes from this app; at least one that is valid now.</param>
/// <param name="Encryption">Keep the content of a token unreadable; at least one that is valid now.</param>
public sealed record AuthorizationServerCertificates(
    IReadOnlyList<X509Certificate2> Signing,
    IReadOnlyList<X509Certificate2> Encryption)
{
    /// <summary>Those of <see cref="Signing"/> and <see cref="Encryption"/> that read tokens but do not make them yet:
    /// new ones that other instances may not have loaded.</summary>
    public IReadOnlyList<X509Certificate2> OnlyReading { get; init; } = [];
}
