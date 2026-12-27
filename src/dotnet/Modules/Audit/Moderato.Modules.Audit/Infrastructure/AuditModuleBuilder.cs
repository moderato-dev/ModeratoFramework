using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Modularity;
using Moderato.Modules.Audit.Infrastructure.Database;

namespace Moderato.Modules.Audit.Infrastructure;

/// <summary>
/// The host's settings of the audit module: which modules it audits (explicit, no scanning) and its database.
/// </summary>
public sealed class AuditModuleBuilder
{
    private readonly List<string> _auditedModules = [];

    internal AuditModuleBuilder()
    {
    }

    internal IReadOnlyList<string> Modules => _auditedModules;

    internal bool HasPlatformSecurityEvents { get; private set; }

    internal bool HasOwnSecurityEvents { get; private set; }

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    /// <summary>Subscribes to the audit records of <paramref name="modules"/>
    /// (<c>&lt;module&gt;.audit-recorded.v1</c>), published by their <c>UseEntityFrameworkAuditing</c>. List every
    /// audited module of the host, once.</summary>
    /// <exception cref="ArgumentException">Not a module name, <c>audit</c> itself, or listed before.</exception>
    public AuditModuleBuilder AuditedModules(params IEnumerable<string> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        foreach (var module in modules)
        {
            if (!ModuleName.IsValid(module))
            {
                throw new ArgumentException(
                    $"'{module}' is not a module name ({ModuleName.Pattern}).",
                    nameof(modules));
            }

            if (module == AuditTables.Schema)
            {
                throw new ArgumentException("The audit module does not audit itself.", nameof(modules));
            }

            if (_auditedModules.Contains(module, StringComparer.Ordinal))
            {
                throw new ArgumentException($"Module '{module}' is listed twice.", nameof(modules));
            }

            _auditedModules.Add(module);
        }

        return this;
    }

    /// <summary>Adds <c>QUERY /api/moderato/audit/security-events/platform</c>: the security events of all tenants, for
    /// platform users (in no tenant) with <c>identity.audit.read-platform-security</c>. Without this call the view does
    /// not exist.</summary>
    public AuditModuleBuilder WithPlatformSecurityEvents()
    {
        HasPlatformSecurityEvents = true;
        return this;
    }

    /// <summary>Adds <c>QUERY /api/moderato/audit/security-events/own</c>: every signed-in user reads the security
    /// events about the own account, never those of someone else. Without this call the view does not exist.</summary>
    public AuditModuleBuilder WithOwnSecurityEvents()
    {
        HasOwnSecurityEvents = true;
        return this;
    }

    /// <summary>The audit module's database: SQL Server (schema <c>audit</c>; tables in
    /// <see cref="AuditTables"/>).</summary>
    /// <param name="connectionString">The connection string; often the application's database (one schema per
    /// module).</param>
    /// <param name="sqlServer">SQL Server options, e.g. <c>sql =>sql.EnableRetryOnFailure()</c>.</param>
    public AuditModuleBuilder UseSqlServer(
        string connectionString,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        Database = (_, options) => options.UseSqlServer(connectionString, sqlServer);
        return this;
    }

    /// <summary>The audit module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>), read
    /// when the first <c>DbContext</c> is built: the host's registration needs no secrets (build-time OpenAPI
    /// generation, tools).</summary>
    public AuditModuleBuilder UseSqlServerConnectionString(
        string name,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null,
        string? fallbackName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Database = (provider, options) => options.UseSqlServer(
            ConnectionString(provider.GetRequiredService<IConfiguration>(), name, fallbackName)
                ?? throw new InvalidOperationException(fallbackName is null
                    ? $"The audit module's connection string '{name}' is missing."
                    : $"The audit module's connection string '{name}' (or '{fallbackName}') is missing."),
            sqlServer);
        return this;
    }

    private static string? ConnectionString(IConfiguration configuration, string name, string? fallbackName) =>
        configuration.GetConnectionString(name) ?? (fallbackName is null
            ? null
            : configuration.GetConnectionString(fallbackName));

    internal void Validate()
    {
        if (Database is null)
        {
            throw new InvalidOperationException(
                "The audit module has no database: add audit.UseSqlServer(connectionString) or "
                + "audit.UseSqlServerConnectionString(name).");
        }
    }
}
