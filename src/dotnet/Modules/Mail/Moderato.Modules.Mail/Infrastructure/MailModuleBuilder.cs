using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.Mail.Infrastructure;

/// <summary>The host's settings of the mail module: which modules queue mail, and its database.</summary>
public sealed class MailModuleBuilder
{
    private readonly List<string> _modules = [];

    internal MailModuleBuilder()
    {
    }

    internal IReadOnlyList<string> Modules => _modules;

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    /// <summary>Lists the modules that queue mail; each also calls <c>m.UseMail&lt;TModule&gt;()</c>.</summary>
    /// <param name="modules">Their names.</param>
    /// <returns>This builder.</returns>
    public MailModuleBuilder UsedBy(params IEnumerable<string> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        _modules.AddRange(modules);
        return this;
    }

    /// <summary>The module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>).</summary>
    /// <param name="name">The name.</param>
    /// <param name="sqlServer">SQL Server options.</param>
    /// <param name="fallbackName">The name to use when the first is missing: often the application's database.</param>
    /// <returns>This builder.</returns>
    public MailModuleBuilder UseSqlServerConnectionString(
        string name,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null,
        string? fallbackName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Database = (provider, options) =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString(name)
                ?? (fallbackName is null ? null : configuration.GetConnectionString(fallbackName))
                ?? throw new InvalidOperationException(
                    $"The mail module's connection string '{name}'"
                    + $"{(fallbackName is null ? "" : $" (or '{fallbackName}')")} is missing.");
            options.UseSqlServer(connectionString, sqlServer);
        };
        return this;
    }

    internal void Validate()
    {
        if (_modules.Count == 0)
            throw new InvalidOperationException("The mail module has no users: add mail.UsedBy(\"<module>\").");

        if (Database is null)
        {
            throw new InvalidOperationException(
                "The mail module has no database: add mail.UseSqlServerConnectionString(name).");
        }
    }
}
